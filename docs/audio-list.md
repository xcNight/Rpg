# 《邊境公會》音樂與音效清單

檔案放進 `unity/Assets/BorderLord/Resources/Audio/music/` 與 `Audio/sfx/`，檔名照下表，遊戲就會自動播放；沒有的檔案就不播。格式建議 **OGG**（檔案小），WAV 也可以。音樂要能**無縫循環**（結尾接回開頭不會有斷點）。

## 一、背景音樂（`music/`）

整體曲風（使用者 2026-12-08 決定）：**原聲樂器的中世紀奇幻＋復古晶片音色混合**。霜溪鎮分三個成長階段，每個地城各一首。每一首的提示詞見第四節。

**找不到細分版本就用通用版**：例如沒有 `town_day_2.ogg` 就播 `town_day.ogg`；連通用版也沒有就安靜。所以可以先放通用版，再慢慢補細分版本。細分版本要程式配合才會播（需求單 A-1），配合之前只會播通用版。

### 長度怎麼抓（一天 6 分鐘）

一天改成實際 6 分鐘（使用者 2026-12-08 決定，1 倍速）。遊戲在 19:20 左右切到夜晚音樂、6:00 左右切回白天，所以：

| 時段 | 遊戲時間 | 1 倍速實際長度 | 建議循環長度 |
|---|---|---|---|
| 白天 | 約 6:00～19:20 | 約 3 分 20 秒 | 1.5～3 分鐘 |
| 晚上 | 約 19:20～6:00 | 約 2 分 40 秒 | 1.5～2.5 分鐘 |

- 每次白天、晚上切換，音樂都會**從頭開始**播。比一個時段還長的曲子，後半段在城鎮裡幾乎聽不到，所以不要超過上表的長度。
- 太短（1 分鐘左右）一個時段會重複 3 次，容易聽膩。
- 加速到 2 倍、3 倍時時段更短，這時以不要太長為優先。
- 練怪區、地城、突襲、劇情不受晝夜影響，維持各表的建議長度。

### 霜溪鎮（目前唯一能玩的城鎮）

| 檔名 | 什麼時候播 | 氣氛 | 建議長度 |
|---|---|---|---|
| `town_day.ogg` | 白天的城鎮（通用版，最常聽到） | 輕快、溫暖的北方小鎮 | 1.5～3 分鐘 |
| `town_day_1.ogg` | 白天，城鎮規模「村」（廢墟重建期） | 單薄、寒冷中帶一點希望 | 2 分鐘 |
| `town_day_2.ogg` | 白天，城鎮規模「鎮」 | 熱鬧起來、有活力 | 2～3 分鐘 |
| `town_day_3.ogg` | 白天，城鎮規模「城」 | 繁榮、自信、樂器最多 | 2～3 分鐘 |
| `town_night.ogg` | 晚上的城鎮（通用版） | 安靜、柔和 | 1.5～2.5 分鐘 |
| `town_night_1.ogg`～`town_night_3.ogg` | 晚上，三個規模（選做） | 同白天的三階段，但安靜版 | 2 分鐘 |

### 野外（練怪區）

| 檔名 | 什麼時候播 | 氣氛 | 建議長度 |
|---|---|---|---|
| `field.ogg` | 任何練怪區（通用版） | 野外、冒險感 | 1.5～2 分鐘 |
| `field_meadow.ogg` | 南邊草原 | 開闊、輕鬆 | 1.5～2 分鐘 |
| `field_forest.ogg` | 東邊森林 | 神祕、帶一點不安 | 1.5～2 分鐘 |
| `field_wastes.ogg` | 西側荒地 | 荒涼、壓迫 | 1.5～2 分鐘 |

### 地城（每個地城各一首）

編號和美術的 `dungeon0_floor.png`～ 一致。

| 檔名 | 地城 | 氣氛 | 建議長度 |
|---|---|---|---|
| `dungeon.ogg` | 任何地城（通用版） | 緊張、低沉 | 1.5～2 分鐘 |
| `dungeon0.ogg` | 哥布林洞窟 | 俏皮又緊張 | 1.5 分鐘 |
| `dungeon1.ogg` | 迷霧森林 | 飄忽、迷離 | 1.5～2 分鐘 |
| `dungeon2.ogg` | 廢棄礦坑 | 金屬、滴水、機械感 | 1.5～2 分鐘 |
| `dungeon3.ogg` | 亡者墓穴 | 陰森、悲傷 | 1.5～2 分鐘 |
| `dungeon4.ogg` | 飛龍斷崖 | 壯闊、強風 | 1.5～2 分鐘 |
| `dungeon5.ogg` | 深淵之門 | 黑暗、史詩 | 2 分鐘 |
| `dungeon6.ogg` | 深淵裂隙（主線完成後） | 深淵之門的變奏 | 2 分鐘 |

### 其他

| 檔名 | 什麼時候播 | 氣氛 | 建議長度 |
|---|---|---|---|
| `raid.ogg` | 魔物突襲時 | 急迫、戰鼓 | 1～1.5 分鐘 |
| `story.ogg` | 劇情對話時 | 抒情、可以襯托對話 | 1.5～2 分鐘 |

之後可以再加：標題畫面、首領戰、結局（提示詞已先寫在第四節）。其他城鎮（王都、瑟瓦港、莫蘭城、卡沙巴、歐瑞爾村）要等新劇情線登場，提示詞也先寫在第四節。

## 二、音效（`sfx/`）

| 檔名 | 什麼時候播 |
|---|---|
| `click.ogg` | 按任何按鈕 |
| `story_next.ogg` | 劇情對話點下一句 |
| `coin.ogg` | 冒險者買東西 |
| `levelup.ogg` | 升級 |
| `quest.ogg` | 委託完成 |
| `build.ogg` | 開工、完工、申請通過 |
| `hire.ogg` | 雇用工人、冒險者登記 |
| `alarm.ogg` | 突襲開始、魔物衝進公會 |
| `death.ogg` | 冒險者陣亡 |
| `victory.ogg` | 守住突襲、打倒深淵之主 |
| `achievement.ogg` | 達成成就 |

音效短一點（0.1～1 秒），音量和音樂差不多就好，遊戲裡可以分開調整。

## 三、怎麼取得音樂

### 1. 自己做（免費，花時間）

| 工具 | 適合 | 費用 |
|---|---|---|
| BeepBox、JummBox（網頁） | 像素風的晶片音樂，很容易上手 | 免費 |
| LMMS | 完整的編曲軟體 | 免費 |
| FL Studio、Reaper | 進階編曲 | 付費（Reaper 有便宜的個人授權） |
| jsfxr、ChipTone（網頁） | 一鍵產生復古音效 | 免費 |

自己做的音樂版權在你手上，最單純。

### 2. 用現成的素材（便宜，要看授權）

- **可以商用的免費素材**：例如 Kenney（音效，CC0）、OpenGameArt、Freesound。每一個檔案的授權都不同：CC0 可以隨便用；CC-BY 要在遊戲裡標註作者；**CC-NC（禁止商用）不能用在要收費的遊戲**。
- **付費素材包**：Unity Asset Store、itch.io 上的音樂包，通常一包幾美元到幾十美元，買一次可以用在自己的遊戲裡。購買前確認授權允許「用在販售的遊戲」。
- **注意**：
  - 每一個素材都要**保留授權證明**（截圖或授權文件），上架後如果有爭議才拿得出來。
  - YouTube 音效庫是給影片用的，不適合放進遊戲。
  - AI 產生的音樂要用付費方案、確認條款允許商用，而且法律上還有不確定性，不建議當主要音樂。

### 3. 找人作曲（品質最好，最花錢）

- **去哪裡找**：Tasker 出任務、104 外包網、巴哈姆特、Discord 的遊戲開發社群、Fiverr（國外）。
- **費用粗估**（行情差很多，以實際報價為準）：
  - 新手或學生作曲者：一首 1～2 分鐘的循環音樂，大約新台幣 3,000～8,000 元。
  - 有經驗的獨立作曲者：一首大約 1～3 萬元。
  - 音效：一個幾百元，或整包委託。
- **這款遊戲的預算**（6 首音樂、10 個音效）：
  - 現成素材為主：約新台幣 0～3,000 元。
  - 委託新手作曲：約 2～6 萬元。
  - 委託有經驗的作曲者：約 8～20 萬元以上。
- **委託時合約要寫清楚**：
  - 可以用在要收費的遊戲（電腦版與手機版都可以）。
  - 是否獨家（別人能不能也用這首）。
  - 可不可以修改、剪輯。
  - 交付格式：OGG／WAV，可以無縫循環。
  - 署名方式，例如列在製作名單。

**建議**：先用免費或便宜的素材把聲音補齊，讓測試者有完整的體驗；確定要上架、預算比較清楚時，再委託作曲替換主要的城鎮與戰鬥音樂。

## 四、各場景的音樂提示詞

給 AI 音樂工具用，也可以直接拿給作曲者當說明。AI 工具多半看得懂英文比較準，所以每一首都附**英文提示詞**，上面是中文說明。

### 寫提示詞的規則

- **每一首都先貼「風格基調」**，再接該場景的描述，不同場景聽起來才像同一款遊戲。
- **不要寫現有遊戲、作曲家、歌名或「像某某的音樂」**，只描述樂器、節奏、情緒。這樣才不會被判定模仿，授權紀錄也寫得清楚。
- **一律純音樂、不要人聲**，結尾要能接回開頭（無縫循環）。生成後用剪輯軟體確認接點，需要的話裁切、淡入淡出。
- 同一個地方的不同版本（例如霜溪鎮三階段、白天和晚上），**用同一段主旋律**，只換樂器多寡和速度，玩家才聽得出是同一個家。AI 工具有「延伸」「變奏」「參考音檔」功能時優先用這些功能，不要每一版都從頭生。
- 生成後記進 `docs/授權紀錄.md`：工具名稱、方案（免費或付費）、日期、提示詞、條款重點。

### 風格基調（每一首都放在最前面）

中文：中世紀奇幻的原聲樂器（魯特琴、木吉他、長笛、豎琴、弦樂、手鼓），加上一點復古遊戲機的晶片音色（方波琶音、柔和的脈衝貝斯）點綴；溫暖、有手作感；純音樂、無人聲；可以無縫循環。

```
Instrumental fantasy game soundtrack. Acoustic medieval instruments (lute, acoustic guitar, wooden flute, harp, small string ensemble, hand percussion) blended with subtle retro 16-bit chiptune textures (soft square-wave arpeggios, gentle pulse bass). Warm, handcrafted feel. No vocals. Seamless loop.
```

### 霜溪鎮：白天三階段

霜溪鎮在北方的刺寒山原，寒冷、礦多、土地貧瘠，有一條小溪和一座舊礦坑。故事開始時剛被北境戰爭打成半座廢墟，年輕的領主艾莉諾帶著鎮民重建。三首用同一段主旋律，越繁榮樂器越多。

**`town_day_1.ogg`　村：廢墟重建期**

單薄、寒冷，但聽得到希望。只有一把魯特琴和長笛，節奏慢，偶爾一點晶片音色像雪光閃爍。

```
[風格基調] Small war-torn northern village rebuilding after a battle. Sparse arrangement: solo lute and a lonely wooden flute carrying a simple, hopeful main theme. Cold mountain air, light chiptune sparkles like snowflakes. Slow tempo around 80 BPM, D minor turning toward D major. Fragile but determined.
```

**`town_day_2.ogg`　鎮：熱鬧起來**

同一段主旋律，加上木吉他刷弦、手鼓和小提琴，鎮上開始有店、有冒險者進出。

```
[風格基調] The same northern village theme, now a growing frontier town. Lute and flute melody joined by strummed acoustic guitar, fiddle and light hand drums. Busy market mornings, adventurers coming and going. Medium tempo around 100 BPM, D major. Cheerful and lively, with a hint of cold mountain wind.
```

**`town_day_3.ogg`　城：繁榮**

同一段主旋律，完整編制：弦樂、長笛、豎琴、手鼓，晶片音色做副旋律。自信、驕傲，「這是我們一手蓋起來的城」。

```
[風格基調] The same northern theme, now a prosperous fortified city. Full arrangement: lute, flute, harp, warm string section, hand drums, chiptune counter-melody. Proud and confident, a sense of achievement after rebuilding from ruins. Around 105 BPM, D major. Bright but still carrying the crisp northern mountain character.
```

`town_day.ogg`（通用版）：還沒有三階段之前，先用 `town_day_2` 的提示詞生成一首當通用版。

### 霜溪鎮：晚上

**`town_night.ogg`（通用版）與 `town_night_1～3.ogg`**

同一段主旋律的安靜版：豎琴、柔和的長笛、篝火旁的撥弦。三階段的差別只在溫暖程度：村是寒夜裡的一盞燈，城是酒館傳出來的笑聲。

```
[風格基調] Quiet night version of the northern village theme. Soft harp and gentle plucked lute, a distant flute, crackling campfire mood, faint chiptune twinkles like stars. Slow, around 70 BPM. Calm, safe, a little lonely.
```

- 第 1 階段在後面加：`Very sparse, a single lantern in the cold dark.`
- 第 3 階段在後面加：`Warmer, distant sounds of a cozy tavern, soft strings.`

### 野外

**`field_meadow.ogg`　南邊草原**：開局的練怪區，哥布林、蝙蝠、老鼠。開闊、輕鬆的冒險感。

```
[風格基調] Open grassy meadow south of a northern town. Light adventurous mood, bouncy acoustic guitar, flute melody, chiptune arpeggios, light percussion. Around 115 BPM, G major. Carefree first steps of an adventure.
```

**`field_forest.ogg`　東邊森林**：野狼、毒蘑菇人、盜匪出沒，迷霧森林和亡者墓穴都在附近。神祕，帶一點不安。

```
[風格基調] Deep pine forest east of the town. Mysterious and slightly uneasy. Low plucked strings, breathy wooden flute, soft hand drum pulse, sparse chiptune echoes like distant birds. Around 90 BPM, E minor. Something is watching from the trees.
```

**`field_wastes.ogg`　西側荒地**：往飛龍斷崖和深淵之門的路，越走越危險。荒涼、風聲、低音壓迫感。

```
[風格基調] Barren rocky wasteland at the edge of the kingdom. Desolate and tense. Low drones, slow frame drum, sparse lute notes, wind-like noise, deep chiptune bass. Around 80 BPM, A minor. Dangerous land where few travelers return.
```

`field.ogg`（通用版）：先用 `field_meadow` 的提示詞。

### 地城（每個地城各一首）

**`dungeon0.ogg`　哥布林洞窟**：第一個地城，新手程度。俏皮又緊張，不要太沉重。

```
[風格基調] Goblin cave, the first dungeon. Playful but tense. Plucky pizzicato strings, bouncy bassoon-like tones, clicking wooden percussion, mischievous chiptune lead. Around 120 BPM, C minor. Sneaky and a little comical.
```

**`dungeon1.ogg`　迷霧森林**：霧裡看不清楚，首領是霧中巨熊。飄忽、迷離。

```
[風格基調] Misty enchanted forest dungeon. Dreamy, disorienting, eerie. Floating harp glissandi, breathy flute, reversed-sounding pads, slow heartbeat drum, wavering chiptune tones. Around 85 BPM, F# minor. Lost in thick fog, a huge beast somewhere nearby.
```

**`dungeon2.ogg`　廢棄礦坑**：舊礦坑，金秤商會偷挖的地方，首領是鐵甲蜈蚣。金屬敲擊、滴水聲、機械感。

```
[風格基調] Abandoned mine dungeon. Dark and mechanical. Metallic anvil-like percussion, dripping water rhythm, low bowed strings, driving chiptune bass ostinato. Around 110 BPM, D minor. Echoing tunnels, rusted rails, something armored crawling in the dark.
```

**`dungeon3.ogg`　亡者墓穴**：骷髏兵、食屍鬼、怨靈。主角在這裡找到白帆貨車的殘骸，所以除了陰森還要帶一點悲傷。

```
[風格基調] Ancient crypt of the dead. Gloomy and sorrowful. Slow organ-like pads, mournful solo cello, distant bell tolls, ghostly chiptune choir tones. Around 75 BPM, B minor. Fear mixed with grief, memories of lost companions.
```

**`dungeon4.ogg`　飛龍斷崖**：高處、強風，首領是赤鱗飛龍。壯闊、高亢、銅管。

```
[風格基調] Windswept cliffs where wyverns nest. Epic and soaring. Bold brass-like chiptune fanfares, galloping string ostinato, war drums, rushing wind. Around 130 BPM, E minor. High altitude, danger from the sky, heroic determination.
```

**`dungeon5.ogg`　深淵之門**：封印裂口，主線的最後決戰。黑暗、史詩。

```
[風格基調] The Abyss Gate, final dungeon at a broken ancient seal. Dark, epic and overwhelming. Deep choir-like pads (no lyrics), heavy taiko-style drums, dissonant strings, distorted chiptune bass, a faint heroic main-theme fragment fighting through. Around 125 BPM, C minor. The fate of the frontier at stake.
```

**`dungeon6.ogg`　深淵裂隙**：主線完成後可以反覆挑戰的地城。用深淵之門的變奏，少一點史詩、多一點挑戰感。

```
[風格基調] Variation of the Abyss Gate theme for a repeatable endgame rift. Relentless and driving rather than tragic. Fast drums, aggressive chiptune arpeggios, low strings. Around 140 BPM, C minor.
```

`dungeon.ogg`（通用版）：先用 `dungeon2` 的提示詞，拿掉「礦坑」的描述。

### 突襲與劇情

**`raid.ogg`　突襲**：魔物攻進城鎮，守城戰。急迫、戰鼓、號角。

```
[風格基調] Monster raid on a frontier town. Urgent battle music. Pounding war drums, alarm-like horn calls, fast string ostinato, intense chiptune lead playing a tense version of the town theme. Around 145 BPM, D minor. Defend the walls!
```

**`story.ogg`　劇情對話**：要襯托對話，不能搶戲。旋律簡單、音量平穩。

```
[風格基調] Gentle background music for story dialogue. Simple, emotional and unobtrusive. Soft lute and harp, warm sustained strings, very light chiptune bell tones. Slow, around 72 BPM, G major. Steady volume, no sudden changes, leaves room for reading.
```

### 之後可以加的曲目（程式還沒有，先寫好）

**標題畫面**：主旋律的完整版，從寒冷到溫暖。

```
[風格基調] Main title theme for a frontier adventurer's guild story. Begins with a lone flute over cold wind, builds into a warm full arrangement with strings, lute, drums and chiptune counter-melody. Hopeful, adventurous. Around 100 BPM, D major.
```

**首領戰**：每個地城最後一層共用一首。

```
[風格基調] Boss battle. Intense and heroic. Driving drums, fast strings, aggressive chiptune lead, brass-like stabs. Around 150 BPM, E minor.
```

**結局**：打倒深淵之主之後。主角失散的夥伴還活著、往南方去了，留一點餘韻。

```
[風格基調] Ending theme. Bittersweet and hopeful. The town's main theme played slowly on solo lute, then joined by strings and harp, ending with a gentle flute line hinting at a new journey south. Around 76 BPM, D major.
```

### 其他城鎮（第二批，等新劇情線登場再用）

這些城鎮在新劇情線（往南追查失散的夥伴）才會出現，提示詞先寫好。檔名暫定 `town_{城鎮}.ogg`，真的要做時再和優化工作區確認。

**`town_sola.ogg`　王都 索拉**：王國中央最大的城市，王宮、貴族、各大商會的總部；主角的白帆商會曾經在這裡，後來被擠出去。莊嚴華麗，但帶一點冷漠疏離。

```
[風格基調] The royal capital at the heart of the kingdom. Grand and elegant: courtly harpsichord-like tones, stately strings, ceremonial brass-like chiptune, measured march rhythm. Beneath the splendor, a cold and distant feeling. Around 96 BPM, B-flat major with minor shadows.
```

**`town_serva.ogg`　瑟瓦港**：潮痕海岸的港都，溫暖、有海洋遺跡，和梅瑞亞自由聯邦的船在這裡靠岸，碼頭上什麼語言都有；領主圓滑愛熱鬧。熱鬧、多種文化混在一起。

```
[風格基調] Bustling warm harbor town on a silver bay. Lively and cosmopolitan: accordion-like tones, mandolin, fiddle, hand claps, waves and gulls, swaying 6/8 sea-shanty rhythm (instrumental), playful chiptune flourishes. Around 110 BPM, F major.
```

**`town_moran.ogg`　莫蘭城**：雙河平原的市集城，王國的糧倉，土地肥沃、氣候溫暖；古老世家，保守、重規矩。安定、豐收、傳統。

```
[風格基調] Old market city between two rivers, the kingdom's granary. Stable, prosperous and traditional: steady lute and recorder, warm strings, gentle pastoral rhythm, flowing river feel, restrained chiptune accents. Around 92 BPM, C major. Proud of its long history.
```

**`town_kasaba.ogg`　卡沙巴**：赤砂沙漠的綠洲小城，遺跡多、探險者和駱駝商隊來來去去，糾紛靠拳頭解決。異國風、粗獷。

```
[風格基調] Oasis town in a red sand desert full of ancient ruins. Exotic and rough-edged: oud-like plucked strings, ney-like flute, darbuka-style hand drums, swaying camel-caravan rhythm, heat-haze chiptune tones. Around 104 BPM, Phrygian mode.
```

**`town_orel.ogg`　歐瑞爾村**：巨木森林裡、蓋在巨木樹根之間的小村，溼熱泥濘，外人很少來，村民伐木採藥，採藥的老婆婆村長打理一切。樸素、自然。

```
[風格基調] Tiny village among the roots of giant trees in a humid forest. Humble and natural: wooden flutes, marimba-like wooden percussion, soft rain, bird-like chiptune chirps, gentle plucked strings. Around 88 BPM, A major (pentatonic). Quiet, earthy and welcoming.
```
