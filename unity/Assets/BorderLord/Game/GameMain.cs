// 遊戲的主控：自動啟動（不需要設定場景）、存讀檔、即時迴圈、地圖點擊、擺放與鋪路、戰鬥小視窗的攝影機。
// 規則全在 BorderLord.Core；這裡只負責把它接上 Unity。
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BorderLord.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BorderLord.App
{
    public sealed class GameMain : MonoBehaviour
    {
        public static GameMain I;

        /// <summary>不需要把任何東西拉進場景：按下播放就自動啟動</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("BorderLord");
            DontDestroyOnLoad(go);
            go.AddComponent<GameMain>();
        }

        // ── 狀態（介面讀這些） ──
        public Game G0;
        public Live Live;
        public int Speed = 1;
        public string Scene = Sim.Town;
        public string Panel;
        /// <summary>對話框：building、unit、event、over；null 是沒有</summary>
        public string Modal;
        public int ModalId;
        public string PlacingId;
        public Tile PlacingAt;
        public bool RoadMode;
        public int QuestDungeon;
        public List<int> Party = new List<int>();
        public int OpenReport = -1;
        /// <summary>公會面板裡展開的冒險團隊</summary>
        public int OpenTeam = -1;
        /// <summary>每個面板目前的分頁</summary>
        public Dictionary<string, string> Tabs = new Dictionary<string, string>();
        /// <summary>最近一次私下行動的結果（顯示在談判卡片上）</summary>
        public string TalkMsg;
        /// <summary>一天的長度（1× 速度時的分鐘數，6～8；存在 PlayerPrefs）。DayScale 是模擬的快慢倍率</summary>
        public int DayMinutes = 6;
        public float DayScale => 6f / DayMinutes;
        /// <summary>需要按兩次確認的按鈕（解雇、拆除、放棄委託、開新局）</summary>
        public string Confirming = "";
        public int Selected = -1;
        public int SelectedBuilding = -1;
        public Tile? Hover;
        public bool PipOn = true, PipMin;
        public int PipExp = -1;
        public string EventResultTitle, EventResultText;
        /// <summary>結算畫面看過、選了「留下來看看」就不再自動跳出</summary>
        public bool OverSeen;
        readonly HashSet<int> seenDepart = new HashSet<int>();

        public CameraRig Rig;
        public Camera PipCam;
        public RenderTexture PipTex;
        WorldView view;
        GameUi ui;
        double acc;
        int storyTicks;
        float saveT;
        bool? paintAdd;
        int paintLast = -1;

        // ── 存檔：三個欄位；寫入時先寫暫存檔再換掉，並保留上一份備份 ──
        public const int Slots = 3;
        public int Slot = 1;
        static string SlotPath(int slot) => Path.Combine(Application.persistentDataPath, slot == 1 ? "borderlord-save.json" : $"borderlord-save-{slot}.json");
        string SavePath => SlotPath(Slot);
        public static string ErrorLogPath => Path.Combine(Application.persistentDataPath, "errors.log");
        /// <summary>劇情文字每秒出現幾個字（設定）</summary>
        public float TextSpeed = 40;
        /// <summary>最近一次發生錯誤的時間（介面顯示提示）</summary>
        public float ErrorAt = -99;

        static Game ReadSave(string path)
        {
            try
            {
                if (File.Exists(path)) return Save.Deserialize(File.ReadAllText(path));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("讀檔失敗：" + e.Message);
            }
            return null;
        }

        /// <summary>某個存檔欄位的摘要（空的回傳 null）</summary>
        public string SlotSummary(int slot)
        {
            if (slot == Slot && G0 != null) return Describe(G0);
            var g = ReadSave(SlotPath(slot)) ?? ReadSave(SlotPath(slot) + ".bak");
            return g == null ? null : Describe(g);
        }

        static string Describe(Game g) => $"{Data.DateLabel(g.Day)}・" + (g.Story.Chapter == 0 ? "序章" : g.Story.Flags.Contains("main_done") ? "主線完成" : $"第 {g.Story.Chapter} 章") + $"・{G.Money(g.Gold)}・公會等級 {Growth.Rank(g)}";

        /// <summary>換到另一個存檔欄位（先存目前的；空的欄位開新局）</summary>
        public void SwitchSlot(int slot)
        {
            if (slot < 1 || slot > Slots || slot == Slot) return;
            SaveNow();
            Slot = slot;
            PlayerPrefs.SetInt("slot", slot);
            Load();
            ResetView();
            SaveNow();
        }

        /// <summary>寫進錯誤記錄檔（太大就從頭開始）</summary>
        void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            try
            {
                var fi = new FileInfo(ErrorLogPath);
                if (fi.Exists && fi.Length > 200_000) fi.Delete();
                File.AppendAllText(ErrorLogPath, $"[{System.DateTime.Now:yyyy-MM-dd HH:mm:ss}] {type}: {message}\n{stack}\n");
            }
            catch { }
            ErrorAt = Time.unscaledTime;
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (Application.isMobilePlatform) Screen.orientation = ScreenOrientation.Portrait;
            PipOn = PlayerPrefs.GetInt("pip", 1) == 1;
            Slot = Mathf.Clamp(PlayerPrefs.GetInt("slot", 1), 1, Slots);
            TextSpeed = PlayerPrefs.GetFloat("textspeed", 40);
            LangKit.Init();
            // 物件目錄（素材、產品、稱號……）：讀存檔與生產都要用
            var itemData = Resources.Load<TextAsset>("Data/items");
            if (itemData != null) Catalog.Load(itemData.text);
            var regionData = Resources.Load<TextAsset>("Data/regions");
            if (regionData != null) Commerce.Load(regionData.text);
            var labelData = Resources.Load<TextAsset>("Data/map_labels");
            if (labelData != null) MapData.Load(labelData.text);
            else Debug.LogError("找不到 Resources/Data/items.json");
            UiKit.TextScale = Mathf.Clamp(PlayerPrefs.GetFloat("textscale", 1), 1, 1.3f);
            Application.logMessageReceived += OnLog;
            AudioKit.Init(gameObject);
            Edition.Apply();
            DayMinutes = Mathf.Clamp(PlayerPrefs.GetInt("daymin", 6), 6, 8);

            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            Rig = new CameraRig(cam)
            {
                Tap = OnTap,
                Hover = OnHover,
                PaintBegin = w => PaintAt(w, true),
                Paint = w => PaintAt(w, false),
                PaintMode = () => RoadMode && Scene == Sim.Town && Modal == null,
            };

            // 戰鬥小視窗用的第二台攝影機，畫到貼圖上
            PipTex = new RenderTexture(640, 400, 16) { filterMode = FilterMode.Point };
            PipCam = new GameObject("Pip Camera").AddComponent<Camera>();
            PipCam.transform.SetParent(transform, false);
            PipCam.orthographic = true;
            PipCam.targetTexture = PipTex;
            PipCam.clearFlags = CameraClearFlags.SolidColor;
            PipCam.backgroundColor = new Color(0.05f, 0.04f, 0.07f);
            PipCam.transparencySortMode = TransparencySortMode.CustomAxis;
            PipCam.transparencySortAxis = new Vector3(0, 1, 0);
            PipCam.enabled = false;

            if (EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
                DontDestroyOnLoad(es);
            }

            Load();
            view = new WorldView();
            ui = new GameUi(this);
            Rig.SetScene(Sim.Town, GuildFocus());
        }

        Vector2 GuildFocus()
        {
            var gd = G0.Buildings.First(b => b.Id == Data.Guild);
            return new Vector2(gd.X + 1.5f, -(gd.Y + 2f));
        }

        // ── 存讀檔 ──
        void Load()
        {
            // 主檔壞掉時用備份
            Use(ReadSave(SavePath) ?? ReadSave(SavePath + ".bak") ?? Core.G.NewGame(System.Environment.TickCount));
        }

        void Use(Game g)
        {
            G0 = g;
            // 電腦版的局可以擴建地圖（舊存檔、從手機匯入的存檔也一樣）；已經長大的城鎮馬上擴建
            if (!Edition.Lite && !g.BigMap)
            {
                g.BigMap = true;
                var log = new List<string>();
                Growth.Expand(g, log);
                foreach (var line in log) Core.G.AddLog(g, line);
            }
            Live = Sim.MakeLive(G0);
            seenDepart.Clear();
            foreach (var e in G0.Expeditions.Where(x => x.Phase != Phase.Gather)) seenDepart.Add(e.Id);
            QuestDungeon = Mathf.Min(G0.Cleared, Data.Dungeons.Length - 1);
            if (G0.Over != null) Modal = "over";
        }

        public void SaveNow()
        {
            try
            {
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, Save.Serialize(G0));
                if (File.Exists(SavePath))
                {
                    File.Copy(SavePath, SavePath + ".bak", true);
                    File.Delete(SavePath);
                }
                File.Move(tmp, SavePath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("存檔失敗：" + e.Message);
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow();
        }

        void OnApplicationQuit() => SaveNow();

        public void NewGame(bool hard = false)
        {
            G0 = Core.G.NewGame(System.Environment.TickCount, hard);
            Live = Sim.MakeLive(G0);
            ResetView();
            SaveNow();
        }

        /// <summary>開新局或換存檔後，畫面狀態回到初始</summary>
        void ResetView()
        {
            Scene = Sim.Town;
            Panel = null;
            Modal = null;
            PlacingId = null;
            RoadMode = false;
            Party.Clear();
            QuestDungeon = 0;
            OpenReport = -1;
            Speed = 1;
            OverSeen = false;
            seenDepart.Clear();
            foreach (var e in G0.Expeditions.Where(x => x.Phase != Phase.Gather)) seenDepart.Add(e.Id);
            QuestDungeon = Mathf.Min(G0.Cleared, Data.Dungeons.Length - 1);
            Rig.SetScene(Sim.Town, GuildFocus());
            ui.PanelChanged();
            ui.ModalChanged();
        }

        /// <summary>手機的返回鍵（電腦是 Esc）：依序關閉對話框、擺放、面板；都沒有就問要不要離開</summary>
        void OnBack()
        {
            if (PhotoMode)
            {
                SetPhotoMode(false);
                return;
            }
            if (G0.Story.Showing != null) return;
            if (Modal == "quit")
            {
                CloseModal();
                return;
            }
            if (Modal != null && Modal != "event" && Modal != "over")
            {
                CloseModal();
                return;
            }
            if (PlacingId != null || RoadMode)
            {
                CancelPlace();
                RoadMode = false;
                return;
            }
            if (Panel != null)
            {
                ClosePanel();
                return;
            }
            if (Modal == null) OpenModal("quit");
        }

        // ── 聲音：依場景換音樂；日誌出現新的一行時播對應的音效 ──
        string lastLog;
        static readonly (string prefix, string sfx)[] logSfx =
        {
            ("⬆️", "levelup"), ("📋 委託完成", "quest"), ("⚔️ 魔物攻進", "alarm"), ("⚔️ 奧斯瓦德", "alarm"), ("💥", "alarm"),
            ("💀", "death"), ("🛒", "coin"), ("🔨", "build"), ("✅", "build"), ("📝", "hire"), ("👷", "hire"), ("🛡️ 守住", "victory"), ("🎉", "victory"),
        };

        string musicKind, musicSub;
        string[] musicNames = { "town_day" };

        void UpdateAudio(float dt)
        {
            var g = G0;
            if (g == null) return;
            // 細分版本（城鎮階段、哪個練怪區、哪個地城）優先，沒有就播通用版。名單只在情況改變時重建
            string kind;
            string sub = null;
            if (g.Story.Showing != null) kind = "story";
            else if (g.Raid != null && g.Raid.Active) kind = "raid";
            else if (Sim.IsDungeon(Scene))
            {
                kind = "dungeon";
                var e = g.Expeditions.FirstOrDefault(x => Sim.DungeonScene(x) == Scene);
                if (e != null) sub = e.Dungeon.ToString();
            }
            else if (Sim.IsField(Scene))
            {
                kind = "field";
                sub = "_" + Sim.FieldOf(Scene);
            }
            else
            {
                kind = WorldView.Darkness(g.Time) > 0.2f ? "town_night" : "town_day";
                sub = "_" + (g.Stage + 1);
            }
            if (kind != musicKind || sub != musicSub)
            {
                musicKind = kind;
                musicSub = sub;
                musicNames = sub != null ? new[] { kind + sub, kind } : new[] { kind };
            }
            AudioKit.Music(musicNames);
            AudioKit.Update(dt);
            if (g.Log.Count == 0) return;
            string last = g.Log[g.Log.Count - 1];
            if (ReferenceEquals(last, lastLog)) return;
            // 從最後一行往回找，直到上次看到的那一行（最多 10 行）
            for (int i = g.Log.Count - 1, n = 0; i >= 0 && n < 10 && !ReferenceEquals(g.Log[i], lastLog); i--, n++)
                foreach (var (prefix, sfx) in logSfx)
                    if (g.Log[i].StartsWith(prefix))
                    {
                        AudioKit.Sfx(sfx);
                        break;
                    }
            lastLog = last;
        }

        /// <summary>
        /// 電腦的快捷鍵：空白鍵暫停／繼續、1～3 切換速度、Q W E R T Y 開關六個面板、Enter 繼續劇情（劇情的選擇要用滑鼠點）
        /// </summary>
        int lastSpeed = 1;
        static readonly (KeyCode key, string panel)[] panelKeys =
        {
            (KeyCode.Q, "build"), (KeyCode.W, "quest"), (KeyCode.E, "board"), (KeyCode.R, "guild"), (KeyCode.T, "store"), (KeyCode.Y, "master"),
        };

        void Hotkeys()
        {
            if (Input.GetKeyDown(KeyCode.F12)) TakeShot();
            if (Input.GetKeyDown(KeyCode.H) && G0.Story.Showing == null && (Modal == null || PhotoMode)) SetPhotoMode(!PhotoMode);
            if (G0.Story.Showing != null)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) ui.StoryNext();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (Speed > 0)
                {
                    lastSpeed = Speed;
                    Speed = 0;
                }
                else Speed = lastSpeed;
            }
            if (Input.GetKeyDown(KeyCode.Alpha1)) Speed = 1;
            if (Input.GetKeyDown(KeyCode.Alpha2)) Speed = 2;
            if (Input.GetKeyDown(KeyCode.Alpha3)) Speed = 4;
            if (Modal != null) return;
            foreach (var (key, panel) in panelKeys)
                if (Input.GetKeyDown(key)) TogglePanel(panel);
        }

        // ── 測試用的廣告畫面（接上 AdMob 之前） ──
        public float adLeft;
        public string AdKind;
        System.Action adDone;

        public void ShowFakeAd(string kind, float seconds, System.Action done)
        {
            AdKind = kind;
            adLeft = seconds;
            adDone = done;
        }

        /// <summary>每格畫面推進測試廣告的倒數，播完給獎勵</summary>
        void StepAd(float dt)
        {
            if (adLeft <= 0) return;
            adLeft -= dt;
            if (adLeft > 0) return;
            var d = adDone;
            adDone = null;
            d?.Invoke();
            SaveNow();
            ui.PanelChanged();
            ui.ModalChanged();
        }

        public void Quit()
        {
            SaveNow();
            Application.Quit();
        }

        // ── 迴圈 ──
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) OnBack();
            if (!Application.isMobilePlatform) Hotkeys();
            float dt = Mathf.Min(0.25f, Time.unscaledDeltaTime);
            UpdateAudio(dt);
            StepAd(dt);
            var g = G0;
            Story.Check(g);
            CheckAchievements(dt);
            if (PhotoMode && (g.Story.Showing != null || Modal != null || g.Event != null)) SetPhotoMode(false);
            bool running = Speed > 0 && Modal == null && g.Over == null && g.Story.Showing == null && adLeft <= 0;
            if (running)
            {
                acc += dt * Speed * DayScale;
                bool newDay = false;
                while (acc >= Sim.Step)
                {
                    acc -= Sim.Step;
                    if (Sim.Tick(g, Live, Sim.Step)) newDay = true;
                    if (g.Over != null || g.Event != null) break;
                    // 劇情條件每 0.5 秒（遊戲時間）檢查一次就夠，4× 速度時省下不少運算
                    if (++storyTicks % 5 == 0)
                    {
                        Story.Check(g);
                        if (g.Story.Showing != null) break;
                    }
                }
                // 新出發的隊伍：自動跳出小視窗
                foreach (var e in g.Expeditions.Where(x => x.Phase != Phase.Gather))
                {
                    if (!seenDepart.Add(e.Id)) continue;
                    if (PipOn)
                    {
                        PipExp = e.Id;
                        PipMin = false;
                    }
                }
                // 正在看的地城打完了，回到城鎮
                if (Sim.IsDungeon(Scene) && !g.Expeditions.Any(e => Sim.DungeonScene(e) == Scene && e.Phase == Phase.Fight)) SetScene(Sim.Town);
                if (newDay)
                {
                    SaveNow();
                    if (g.Story.Showing == null && Modal == null && (g.Raid == null || !g.Raid.Active)) Ads.MaybeInterstitial(g.Day);
                }
            }
            if (Modal == null && g.Event != null) Modal = "event";
            // 試玩版玩到底：跳出一次購買畫面
            if (Modal == null && g.Story.Showing == null && License.TrialOver(g) && !g.Story.Flags.Contains("trial_seen"))
            {
                g.Story.Flags.Add("trial_seen");
                OpenModal("trial");
            }
            if (Modal == null && g.Over != null && !OverSeen)
            {
                Modal = "over";
                SaveNow();
            }
            saveT += dt;
            if (saveT > 5)
            {
                saveT = 0;
                SaveNow();
            }

            Rig.Update();
            // 地城：鏡頭跟著戰鬥（玩家手動移動後暫停 3 秒）
            if (Sim.IsDungeon(Scene) && Time.unscaledTime - Rig.LastManual > 3)
            {
                var pts = Live.Units.Where(u => u.Scene == Scene).Select(u => (u.X, u.Y)).Concat(Live.Monsters.Where(m => m.Scene == Scene).Select(m => (m.X, m.Y))).ToList();
                if (pts.Count > 0)
                {
                    var c = WorldView.ToWorld(Scene, pts.Average(p => p.X), pts.Average(p => p.Y));
                    Rig.Follow(c, dt);
                }
            }

            var ghostOk = PlacingId != null && Town.WhyNotApply(g, PlacingId, PlacingAt.X, PlacingAt.Y) == null;
            view.Render(g, Live, new WorldView.Opts
            {
                Scene = Scene,
                Selected = Selected,
                SelectedBuilding = SelectedBuilding,
                GhostId = Scene == Sim.Town ? PlacingId : null,
                Ghost = PlacingAt,
                GhostOk = ghostOk,
                RoadMode = RoadMode && Scene == Sim.Town,
                Hover = Hover,
            });
            UpdatePip();
            ui.Refresh(view.Labels);
        }

        // ── 戰鬥小視窗 ──
        public Expedition PipTarget()
        {
            var list = G0.Expeditions.Where(e => e.Phase != Phase.Gather).ToList();
            if (list.Count == 0) return null;
            return list.FirstOrDefault(e => e.Id == PipExp) ?? list[0];
        }

        public bool PipVisible()
        {
            var e = PipTarget();
            return PipOn && e != null && Scene != Sim.DungeonScene(e);
        }

        void UpdatePip()
        {
            var e = PipTarget();
            bool show = PipVisible() && !PipMin && e.Phase == Phase.Fight;
            PipCam.enabled = show;
            if (!show) return;
            var b = WorldView.Bounds(Sim.DungeonScene(e));
            float aspect = (float)PipTex.width / PipTex.height;
            PipCam.orthographicSize = Mathf.Max(b.height / 2, b.width / 2 / aspect);
            PipCam.transform.position = new Vector3(b.center.x, b.center.y, -10);
        }

        // ── 場景與地圖操作 ──
        public void SetScene(string scene, Vector2? focus = null)
        {
            Scene = scene;
            Hover = null;
            if (scene != Sim.Town)
            {
                PlacingId = null;
                RoadMode = false;
            }
            Rig.SetScene(scene, focus);
        }

        Unit UnitAt(Vector3 w)
        {
            Unit best = null;
            float bestD = 0.8f;
            foreach (var u in Live.Units)
            {
                if (u.Scene != Scene || u.Goal.Type == Goal.Inside) continue;
                var p = WorldView.ToWorld(u.Scene, u.X, u.Y) + new Vector3(0, 0.55f, 0);
                float d = Vector2.Distance(p, w);
                if (d < bestD)
                {
                    bestD = d;
                    best = u;
                }
            }
            return best;
        }

        void OnTap(Vector3 w)
        {
            if (Modal != null || G0.Story.Showing != null) return;
            var t = WorldView.ToTile(Scene, w);
            if (Scene == Sim.Town && PlacingId != null)
            {
                var s = World.ShapeOf(PlacingId);
                var at = new Tile(t.X - s.W / 2, t.Y - s.H / 2);
                bool same = at.Equals(PlacingAt);
                PlacingAt = at;
                // 滑鼠：點一下就蓋；觸控：第一下選位置，第二下（同位置）確定
                bool mouse = Input.touchCount == 0;
                if ((mouse || same) && Town.WhyNotApply(G0, PlacingId, at.X, at.Y) == null) ConfirmPlace();
                return;
            }
            if (Scene == Sim.Town && RoadMode) return;
            var unit = UnitAt(w);
            if (unit != null)
            {
                Selected = unit.Id;
                OpenModal("unit", unit.Id);
                return;
            }
            if (Scene == Sim.Town)
            {
                bool inBounds = t.X >= 0 && t.Y >= 0 && t.X < World.TownW && t.Y < World.TownH;
                int uid = inBounds ? World.Occupancy(G0.Buildings)[World.TileIndex(t.X, t.Y)] : 0;
                if (uid != 0)
                {
                    SelectedBuilding = uid;
                    OpenModal("building", uid);
                    return;
                }
                // 出口的小路或路牌：切換到練怪區／打開出征
                var signs = WorldView.SignTiles();
                foreach (var f in Data.FieldList)
                {
                    var exit = Data.Fields[f].Exit;
                    var sign = signs[exit];
                    bool near = World.Exits[exit].Path.Any(p => Mathf.Abs(p.X - t.X) + Mathf.Abs(p.Y - t.Y) <= 1) || (Mathf.Abs(sign.X - t.X) <= 1 && Mathf.Abs(sign.Y - t.Y) <= 1);
                    if (near && !World.InTown(t.X, t.Y, G0.Expand))
                    {
                        if (G0.Fame >= Data.Fields[f].Fame) SetScene(Sim.FieldScene(f));
                        return;
                    }
                }
                if (World.Exits["gate"].Path.Any(p => Mathf.Abs(p.X - t.X) <= 1 && p.Y == t.Y) && !World.InTown(t.X, t.Y, G0.Expand))
                {
                    OpenPanel("quest");
                    return;
                }
                if (World.InTown(t.X, t.Y, G0.Expand)) OpenPanel("build");
                return;
            }
            if (Sim.IsField(Scene))
            {
                var ent = World.FieldEntrance(Sim.FieldOf(Scene));
                if (Mathf.Abs(ent.X - t.X) + Mathf.Abs(ent.Y - t.Y) <= 2) SetScene(Sim.Town);
            }
        }

        void OnHover(Vector3 w)
        {
            if (Scene != Sim.Town || Modal != null) return;
            var t = WorldView.ToTile(Scene, w);
            Hover = t;
            if (PlacingId != null)
            {
                var s = World.ShapeOf(PlacingId);
                PlacingAt = new Tile(t.X - s.W / 2, t.Y - s.H / 2);
            }
        }

        void PaintAt(Vector3 w, bool begin)
        {
            var t = WorldView.ToTile(Sim.Town, w);
            Hover = t;
            if (Actions.WhyNotRoad(G0, t.X, t.Y) != null) return;
            int i = World.TileIndex(t.X, t.Y);
            if (begin)
            {
                paintAdd = !G0.Roads.Contains(i);
                paintLast = -1;
            }
            if (paintAdd == null || i == paintLast) return;
            paintLast = i;
            if (G0.Roads.Contains(i) != paintAdd.Value) Actions.ToggleRoad(G0, t.X, t.Y);
        }

        // ── 介面呼叫的操作 ──
        public void OpenPanel(string p)
        {
            Panel = p;
            if (p == "quest")
            {
                G0.Unread = 0;
                OpenReport = G0.Reports.Count > 0 ? 0 : -1;
                QuestDungeon = Mathf.Min(QuestDungeon, G0.Cleared, Data.Dungeons.Length - 1);
            }
            ui.PanelChanged();
        }

        public void TogglePanel(string p)
        {
            if (Panel == p) ClosePanel();
            else OpenPanel(p);
        }

        public void ClosePanel()
        {
            Panel = null;
            ui.PanelChanged();
        }

        public void OpenModal(string kind, int id = 0)
        {
            Modal = kind;
            ModalId = id;
            ui.ModalChanged();
        }

        public void CloseModal()
        {
            if (Modal == "event") return;
            Modal = null;
            Selected = -1;
            SelectedBuilding = -1;
            ui.ModalChanged();
        }

        public void StartPlacing(string id)
        {
            RoadMode = false;
            Panel = null;
            SetScene(Sim.Town);
            PlacingId = id;
            // 放在離畫面中央最近、可以蓋的位置
            var s = World.ShapeOf(id);
            var center = WorldView.ToTile(Sim.Town, Rig.Cam.transform.position);
            Tile best = new Tile(center.X - s.W / 2, center.Y - s.H / 2);
            int bestD = int.MaxValue;
            var reserved = Town.Reserved(G0);
            for (int y = 0; y < World.TownH; y++)
                for (int x = 0; x < World.TownW; x++)
                {
                    if (World.WhyNotPlace(reserved, id, x, y, G0.Expand) != null) continue;
                    int d = Mathf.Abs(x - (center.X - s.W / 2)) + Mathf.Abs(y - (center.Y - s.H / 2));
                    if (d < bestD)
                    {
                        bestD = d;
                        best = new Tile(x, y);
                    }
                }
            PlacingAt = best;
            ui.PanelChanged();
        }

        public void ConfirmPlace()
        {
            if (PlacingId == null) return;
            // 蓋建築要先向領主申請：費用先交給領主保管，隔天早上有答覆
            if (Town.Apply(G0, PlacingId, PlacingAt.X, PlacingAt.Y) != null)
            {
                PlacingId = null;
                SaveNow();
                ui.PanelChanged();
            }
        }

        public void CancelPlace() => PlacingId = null;

        /// <summary>看完劇情的一個場景</summary>
        public void FinishStory(int choice = -1)
        {
            Story.Finish(G0, choice);
            SaveNow();
            ui.PanelChanged();
        }

        public void StartRoads()
        {
            PlacingId = null;
            Panel = null;
            SetScene(Sim.Town);
            RoadMode = true;
            ui.PanelChanged();
        }

        public void FindUnit(int id)
        {
            var u = Live.Units.FirstOrDefault(x => x.Id == id);
            if (u == null) return;
            SetScene(u.Scene, WorldView.ToWorld(u.Scene, u.X, u.Y));
            Selected = u.Id;
            Panel = null;
            ui.PanelChanged();
        }

        public void SetTextSpeed(float k)
        {
            TextSpeed = k;
            PlayerPrefs.SetFloat("textspeed", k);
        }

        public void SetDayMinutes(int min)
        {
            DayMinutes = Mathf.Clamp(min, 6, 8);
            PlayerPrefs.SetInt("daymin", DayMinutes);
        }

        // ── 成就：每兩秒檢查一次 ──
        float achT;

        void CheckAchievements(float dt)
        {
            achT += dt;
            if (achT < 2) return;
            achT = 0;
            var got = AchievementKit.Check(G0);
            if (got.Count == 0) return;
            Notice("成就達成：" + string.Join("、", got.Select(d => d.Name)));
            AudioKit.Sfx("achievement");
        }

        public void SetTextScale(float k)
        {
            UiKit.TextScale = k;
            PlayerPrefs.SetFloat("textscale", k);
        }

        // ── 提示訊息（顯示在畫面上方幾秒） ──
        public string NoticeText = "";
        public float NoticeAt = -99;

        public void Notice(string text)
        {
            NoticeText = text;
            NoticeAt = Time.unscaledTime;
        }

        // ── 存檔匯出、匯入 ──
        public static string ExportPath => Path.Combine(Application.persistentDataPath, "borderlord-export.txt");

        public void ExportSave()
        {
            SaveNow();
            string code = Save.ExportCode(G0);
            GUIUtility.systemCopyBuffer = code;
            try
            {
                File.WriteAllText(ExportPath, code);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("匯出存檔失敗：" + e.Message);
            }
            Notice($"存檔代碼已複製到剪貼簿（{code.Length} 字）");
        }

        /// <summary>從剪貼簿匯入（剪貼簿不是存檔代碼時，改讀匯出的檔案）；蓋掉目前欄位前先備份</summary>
        public void ImportSave()
        {
            var g = Save.ImportCode(GUIUtility.systemCopyBuffer);
            if (g == null && File.Exists(ExportPath)) g = Save.ImportCode(File.ReadAllText(ExportPath));
            if (g == null)
            {
                Notice("剪貼簿裡沒有有效的存檔代碼");
                return;
            }
            try
            {
                SaveNow();
                if (File.Exists(SavePath)) File.Copy(SavePath, SavePath + ".before-import", true);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("匯入前備份失敗：" + e.Message);
            }
            Use(g);
            ResetView();
            SaveNow();
            Notice("已匯入存檔：" + Describe(g));
        }

        // ── 拍照模式、截圖 ──
        public bool PhotoMode;
        public static string ShotDir => Path.Combine(Application.persistentDataPath, "Screenshots");

        public void SetPhotoMode(bool on)
        {
            if (PhotoMode == on) return;
            PhotoMode = on;
            if (on)
            {
                Panel = null;
                ui.PanelChanged();
            }
            ui.SetPhotoMode(on);
        }

        bool shooting;

        public void TakeShot()
        {
            if (!shooting) StartCoroutine(Shot());
        }

        System.Collections.IEnumerator Shot()
        {
            shooting = true;
            if (PhotoMode) ui.ShowPhotoBar(false);
            yield return new WaitForEndOfFrame();
            string path = null;
            try
            {
                // 直接讀這一格畫好的畫面（含介面）；只用核心功能，不需要另外的截圖模組
                var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                tex.Apply();
                var png = tex.EncodeToPNG();
                Destroy(tex);
                Directory.CreateDirectory(ShotDir);
                path = Path.Combine(ShotDir, $"borderguild-{System.DateTime.Now:yyyyMMdd-HHmmss}.png");
                File.WriteAllBytes(path, png);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("截圖失敗：" + e.Message);
            }
            if (PhotoMode) ui.ShowPhotoBar(true);
            AudioKit.Sfx("click");
            Notice(path != null ? "截圖已存好：" + Path.GetFileName(path) : "截圖失敗");
            shooting = false;
        }

        public void SetPip(bool on)
        {
            PipOn = on;
            PlayerPrefs.SetInt("pip", on ? 1 : 0);
        }
    }
}
