# 邊境公會（Unity 版）

《邊境公會》的 Unity 專案（Unity 6），電腦版（Windows）與手機版（Android）共用。網頁版（`../lord/`、`../src/lord/`）保留為原型與對照。

## 目前進度

| 階段 | 內容 | 狀態 |
|---|---|---|
| 1 | 專案骨架；核心邏輯移植成 C#（資料、地圖與尋路、即時模擬、地城戰鬥、生產、委託、事件、存檔、平衡機器人）；單元測試 | ✅ 完成 |
| 2 | 畫面與操作：鏡頭拖曳縮放、地圖與人物、底部導覽與面板、戰鬥小視窗、中文字型、依美術清單讀取自製圖 | ✅ 完成（待在編輯器裡實際試玩） |
| 3 | Android 打包設定、實機測試 | 之後 |

**玩法改版中**：玩家從領主改成公會長，設計見 `../docs/guild-design.md`、故事見 `../docs/guild-story.md`。改版第 1 階段（身分與土地：領主、信任度、建設申請、劇情系統、序章前半）、第 2 階段（24 小時制、營業時間、工人、冒險團隊、委託招標、素材收購、序章後半）、第 3 階段（店的定價、貸款）、第 4 階段（偵察兵、公會兵、第一章）、第 5 階段（外來商人、三方談判、合作與收購、第二章）、第 6 階段（突襲、城防協議、第三四章與結局）與第 7 階段（公會等級、繁榮度與城鎮規模、深淵裂隙）都已完成。

核心邏輯和網頁版的行為一致：同一套亂數演算法與四捨五入規則；機器人 40 局的通關率 55%（網頁版 57.5%），陣亡、攻破地城數都在隨機誤差內。

## 開啟專案

1. 安裝 **Unity Hub**，再從 Hub 安裝 **Unity 6.3 LTS**（6000.3 系列，目前用 6000.3.30f1），勾選 **Android Build Support**（含 OpenJDK 與 Android SDK & NDK）。
2. Unity Hub →「Add」→「Add project from disk」→ 選這個 `unity/` 資料夾。
3. 第一次開啟時：
   - 如果 Hub 說找不到 `ProjectSettings/ProjectVersion.txt` 裡的版本，選你安裝的 Unity 6 版本開啟即可。
   - Unity 會自動下載 `Packages/manifest.json` 列出的套件（Newtonsoft JSON、Test Framework 等），並產生其他設定檔。
4. 執行測試：選單 **Window → General → Test Runner** → **EditMode** → **Run All**。應該全部通過。

## 在編輯器裡試玩

1. 不需要設定場景或拉任何東西：直接按上方的 **▶ 播放**，遊戲會自動啟動（`GameMain` 用 `RuntimeInitializeOnLoadMethod` 自己建立）。
2. 在 **Game** 分頁上方的解析度選單選畫面大小：測手機版選 **1080×1920（直式）**，測電腦版選 **1920×1080（橫式）**；沒有的話按「+」新增固定解析度。畫面寬大於高時自動換成橫式介面。
3. 操作：
   - 滑鼠左鍵拖曳移動地圖、滾輪縮放；手機上是單指拖曳、雙指縮放。
   - 點建築、點人物看資料；點空地打開「建設」。
   - 底部導覽：建設、地城、委託、公會、倉庫、公會長（有些要劇情推進後才出現）。
   - 鋪路模式中，左鍵拖曳是畫路；要移動地圖用右鍵或中鍵拖曳。
   - 快捷鍵：空白鍵暫停、1～3 速度、Q～Y 開關面板、Enter 下一句、Esc 關閉、H 拍照模式、F12 截圖。
4. 存檔在 `Application.persistentDataPath`（「公會長 → 設定」裡會寫實際位置），每 5 秒與每天結束時自動存。想重來可以在「公會長 → 設定」最下面按「重新開始一局」。
5. 在編輯器裡會自動當成電腦版完整版；要測手機版、試玩版、廣告，到「公會長 → 設定 → 測試工具」打開模擬開關。測試流程見 `../docs/test-checklist.md`。

## 打包

Unity 上方選單 **邊境公會**：
- **設定 Android 打包**／**打包 Android（AAB）**：IL2CPP、ARM64、Android 8.0 以上、直式、AAB。上架前要把 `Editor/BuildSetup.cs` 裡的 `AppId` 改成自己的，並在 Player Settings → Publishing Settings 建立簽章金鑰（keystore），**金鑰一定要備份**。打包 Android 需要在 Unity Hub 安裝 Android Build Support。
- **設定 Windows 打包**／**打包 Windows**／**打包 Windows（開發版，含測試工具）**：視窗模式、可以調整大小。

專案沒有場景時，會自動建立 `Assets/BorderLord/Main.unity`（空場景，遊戲會自己啟動）。輸出在 `unity/Builds/`。

## 程式結構

- `Core/`：遊戲規則（純 C#，和網頁版行為一致），有單元測試。
- `Game/`：Unity 畫面與操作，組件 `BorderLord.Game`（命名空間 `BorderLord.App`）。

| 檔案 | 內容 |
|---|---|
| `GameMain.cs` | 自動啟動、存讀檔、即時迴圈、地圖點擊、擺放與鋪路、戰鬥小視窗攝影機 |
| `GameUi.cs` | 所有介面：資源列、速度、場景標籤、底部導覽與六個面板、對話框、小視窗、名字與飄字 |
| `WorldView.cs` | 把模擬畫成 Sprite：地面、道路、建築、人物、魔物、血條、擺放預覽、日夜 |
| `CameraRig.cs` | 鏡頭與地圖輸入（拖曳、縮放、點擊、畫路） |
| `ArtLib.cs` | 圖案來源：有自製圖就用，沒有就用 `PixArt` 畫的佔位圖 |
| `PixArt.cs` | 程式畫的地圖佔位圖（像素風、有外框）：地面、城牆、樹、建築、人物、魔物 |
| `UiArt.cs` | 程式畫的介面圖（奇幻風）：木框、羊皮紙、立體按鈕、進度條、像素小圖示 |
| `Pix.cs`、`PixUnity.cs` | 畫圖用的小畫布；轉成 Unity 貼圖的部分另外放 |
| `UiKit.cs`、`PressFx.cs`、`Txt.cs` | 建立 uGUI 元件的工具（配色、九宮格框、按鈕、清單）、按下的縮放回饋、中文字型、emoji 轉文字 |

- `Editor/ArtImporter.cs`：自製美術圖自動設成像素風格式。
- `Resources/Art/`：放自製美術圖的地方。

`../tools/ArtPreview/` 在沒有 Unity 的環境把程式畫的圖輸出成 PNG（城鎮全景、建築各等級、人物、魔物、練怪區、地城、介面元件），方便檢查：

```bash
cd tools/ArtPreview && dotnet run -- ../../preview
```

`../tools/UnityCheck/` 用 NuGet 上的 UnityEngine 2021.3 參考組件，在沒有 Unity 的環境對 `Core` 與 `Game` 做編譯檢查（`dotnet build`）。能在那裡編譯，表示只用到 Unity 2021.3 以來都有的 API。

## 資料夾結構

```
unity/
├── Assets/BorderLord/
│   ├── Core/     核心邏輯（純 C#，不依賴 UnityEngine，組件 BorderLord.Core）
│   └── Tests/    單元測試（NUnit，只在編輯器裡，組件 BorderLord.Tests）
├── Packages/manifest.json
└── ProjectSettings/ProjectVersion.txt
```

`Core` 的主要檔案：

| 檔案 | 內容 |
|---|---|
| `Data.cs` | 職業、建築、地城、素材、配方、練怪區等所有數值 |
| `State.cs` | 一局的狀態、亂數、冒險者數值、升級 |
| `World.cs` | 城鎮地圖、建築形狀、擺放規則、出口、尋路 |
| `Actions.cs` | 玩家操作（建造、鋪路、招募、出征、領主行動） |
| `Day.cs` | 每日結算（施工、稅收、薪水、來訪、委託、事件） |
| `Sim.cs` | 即時模擬：城鎮、練怪區、地城三種場景，共用戰鬥與遠征流程 |
| `Economy.cs`、`Quests.cs`、`Events.cs` | 生產與掉落、委託與招標、隨機事件 |
| `Save.cs` | 存檔（JSON）與讀檔驗證 |
| `Town.cs` | 領主：信任度、建設申請與審核、繳稅、領主自己蓋民宅 |
| `Guild.cs` | 公會櫃台：營業時間、工人與崗位、收購素材、登記、冒險團隊、貸款 |
| `Staff.cs` | 偵察兵（探查與回報、地城的發現）、公會兵 |
| `Merchants.cs` | 外來商人：開店、收購素材、市集用地的三方談判、合夥與收購 |
| `Raids.cs` | 魔物突襲：排程、預警、緊急委託的獎金分配、城防協議（城鎮裡的戰鬥在 `Sim.cs`） |
| `Growth.cs` | 公會等級、繁榮度與城鎮規模、一般商人進駐 |
| `Story.cs` | 劇情：場景（對話）、觸發條件、章節目標 |
| `Bot.cs` | 平衡用的自動遊玩機器人 |

## 在 Unity 以外測試核心邏輯

`../tools/CoreTests/` 是一個 .NET 測試專案，直接編譯 `Core` 與 `Tests` 的程式碼，不需要開 Unity：

```bash
cd tools/CoreTests && dotnet test
```

平衡模擬的「勝率」是機器人在 120 天內完成主線的比例（環境變數 `BOT_DAYS` 可以改天數）。40 局的平衡模擬比較久，要手動指定（環境變數 `BOT_GAMES` 可以改局數，局數越多誤差越小）：

```bash
cd tools/CoreTests && dotnet test --filter "FullyQualifiedName~平衡模擬_40局" --logger "console;verbosity=detailed"
```

測試專案把 C# 版本鎖在 9.0（Unity 6 支援的版本），避免寫出 Unity 編譯不過的語法。

## 美術

美術規格見 `../docs/lord-art.md`，Unity 版沿用同一份清單（PNG、透明背景、一格 16×16 或 `@2x` 的 32×32、檔名與資料夾結構相同）。

把圖放進 **`Assets/BorderLord/Resources/Art/`**（底下分 `buildings/`、`units/`、`monsters/`、`tiles/`），Unity 會自動設好匯入格式，按播放就會換上；沒有圖的部分繼續用程式畫的佔位圖形。

和網頁版的差別：Unity 的文字元件畫不出彩色 emoji，介面上的圖示改成文字（例如「礦石 3」），建築招牌改成像素小圖示。
