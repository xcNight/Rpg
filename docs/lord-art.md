# 《邊境領主》美術清單

這份文件列出遊戲裡所有可以換成自製美術的圖，以及每張圖的尺寸、檔名與畫法。

**可以分批交。** 還沒畫的圖會繼續用目前程式畫的圖形，遊戲隨時都能玩。建議的順序見最後一節。

---

## 一、共通規格

### 格子與比例

- 遊戲的一格是 **16×16 像素**（以下稱「1 格」）。畫面會依螢幕放大 2～4 倍顯示，所以**像素風**最適合，放大後也不會糊。
- 可以選兩種精細度，**整批圖用同一種**比較好看：
  - **1 倍**：一格 16×16。以下所有尺寸照寫的畫。
  - **2 倍**：一格 32×32，比較細緻。以下所有尺寸乘以 2，並在**檔名結尾加上 `@2x`**，例如 `tavern_lv1@2x.png`、`warrior_walk@2x.png`。
- 下文的尺寸一律以 **1 倍** 表示。
- **已決定用 2 倍（使用者 2026-12-29）**：之後所有圖都畫成 2 倍（一格 32×32），檔名加 `@2x`。例如建築寫「寬 32」就畫 64、角色每格 24×24 就畫 48×48。程式畫的暫代圖維持 16 格，等正式圖換上。
- 2 倍的地面需要程式配合才看得到細節（需求 A-3）；建築、角色、魔物、裝飾放進去就會照 2 倍顯示。

### 檔案

- **PNG、透明背景**。
- 檔名全部用**英文小寫**，照下面表格命名，放在對應的資料夾裡。
- 交給我時，保留資料夾結構壓成一個 zip，或直接在對話裡上傳也可以。

```
art/
├── buildings/   建築
├── units/       冒險者與領主
├── monsters/    魔物
├── portraits/   劇情頭像
└── tiles/       地面、道路、樹木、地城
```

### 動畫的畫法（角色與魔物）

- **一個動作一個檔案**，各個畫面**由左到右排成一列**。
- **每一格畫面都是正方形**。遊戲用「圖片高度」當作一格的寬度，自動算出有幾格，所以畫幾格都可以。
  - 例：每格 24×24 的走路動畫畫了 4 格 → 整張圖是 96×24。
- **全部面向右邊**。往左走時遊戲會自動左右翻轉。
- **腳底踩在每格畫面的最底部、左右置中**。遊戲會把這個點對準角色在地圖上的位置。

---

## 二、建築（`art/buildings/`）

### 怎麼對齊

- 每棟建築佔的格子不一樣，有些不是長方形（見下表的「形狀」，`#` 是建築，`.` 是空地，`D` 是門口）。
- **圖片寬度 = 形狀的格數寬 × 16**。
- **圖片高度可以比佔地高**，多出來的部分會往上凸出（屋頂、旗子、煙囪）。例如佔地 2×2 的酒館，圖可以畫成 32×44。
- 遊戲把**圖片的左下角對齊建築佔地的左下角**。
- **門要畫在「門口」那一欄的正上方**（冒險者會從那裡進出）。
- 不是長方形的建築，空地那幾格請保持透明。

### 清單

| 建築 | 代號 | 形狀 | 佔地 | 圖片寬度 | 建議高度 | 門在第幾欄（從 0 起算） |
|---|---|---|---|---|---|---|
| 冒險者公會 | `guild` | `###` `###` `###` | 3×3 | 48 | 48～72 | 1（中間） |
| 酒館 | `tavern` | `##` `##` | 2×2 | 32 | 32～48 | 0（左） |
| 民宅 | `house` | `#` | 1×1 | 16 | 16～28 | 0 |
| 旅店 | `inn` | `###` `###` | 3×2 | 48 | 32～52 | 1（中間） |
| 武器店 | `weapon` | `##` `##` | 2×2 | 32 | 32～48 | 1（右） |
| 防具店 | `armor` | `##` `##` | 2×2 | 32 | 32～48 | 0（左） |
| 藥鋪 | `apothecary` | `#` `#` | 1×2 | 16 | 32～44 | 0 |
| 訓練場（領主的城防軍） | `training` | `###` `##.` | L 形 | 48 | 32～40 | 0（左） |
| 神殿 | `temple` | `.#.` `###` `###` | 十字形 | 48 | 48～72 | 1（中間） |
| 領主宅邸 | `manor` | `###` `###` | 3×2 | 48 | 32～56 | 1（中間） |

**第二階段新增的建築**（2026-12-08，優化工作區已用程式畫了暫代圖）：

| 建築 | 代號 | 誰的 | 形狀 | 佔地 | 圖片寬度 | 建議高度 | 門在第幾欄 | 特徵建議 |
|---|---|---|---|---|---|---|---|---|
| 城防塔樓 | `tower` | 領主 | `#` | 1×1 | 16 | 32～48 | 0 | 細高的石塔、垛口、旗子；最多蓋 3 座 |
| 水井 | `well` | 領主 | `#` | 1×1 | 16 | 16～24 | 0 | 石砌井口、木頂、水桶 |
| 公園 | `park` | 領主 | `##` `##` | 2×2 | 32 | 32～40 | 0（左） | 樹、長椅、小花圃；矮，主要是地面 |
| 公共倉庫 | `depot` | 領主 | `##` `##` | 2×2 | 32 | 32～44 | 0（左） | 大木門、木箱、麻袋 |
| 財務所 | `treasury` | 領主 | `##` `##` | 2×2 | 32 | 32～48 | 1（右） | 石造、比較氣派，門口有錢袋或天秤的招牌 |
| 民務所 | `civic` | 領主 | `##` `##` | 2×2 | 32 | 32～48 | 0（左） | 公告欄、卷軸招牌 |
| 農地 | `farm` | 居民 | `###` `###` | 3×2 | 48 | 32～40 | 0（左） | 田畦、作物、小木屋或稻草人；矮 |
| 畜牧場 | `ranch` | 居民 | `###` `###` | 3×2 | 48 | 32～40 | 0（左） | 木柵欄、羊、小畜舍 |
| 雜貨店 | `store` | 居民 | `##` | 2×1 | 32 | 24～40 | 0（左） | 小攤或小店面、遮雨棚、籃子 |

- 檔名照下面「每棟要畫的圖」的規則，例如 `tower.png`、`farm_lv1.png`、`store_build.png`。
- 形狀與門口以程式 `Core/Data.cs` 的 `Buildings` 為準（形狀最下面一列的 `D` 就是門口）。
- 農地、公園這種「平的」建築，圖可以幾乎不往上凸，讓後面的建築不會被擋住。

### 用 AI 生成建築的做法（2 倍）

- 畫成 2 倍：寬度是上表「圖片寬度」× 2（公會 96、酒館 64、民宅 32），高度也照上表 × 2。
- 視角和地面一致：略帶 3/4 俯視，看得到朝南的正面牆和屋頂；**建築底邊是一條水平線**，門開在正面牆上、對準「門口」那一欄。
- 一張圖放幾棟、洋紅色背景，生成後交給美術音樂工作區整理（縮成真正的像素、對齊寬度、去背、檢查門的位置）。
- 第 1 批（公會、酒館、民宅）的提示詞見對話紀錄中的「建築_GPT提示詞_第1批」；之後各批照同樣格式。

### 已交圖（2 倍）

| 檔案 | 尺寸 | 門的位置 | 來源 |
|---|---|---|---|
| `guild@2x.png` | 96×123 | 第 1 欄（中間）✅ | Gemini 生成（2026-12-29），`tools/ArtPreview/ai_buildings_2x.py` 整理 |
| `tavern@2x.png` | 64×75 | 第 0 欄（左）✅；左邊掛著酒杯招牌，所以建築本體稍窄 | 同上 |
| `house@2x.png` | 32×50 | 第 0 欄 ✅ | 同上 |
| `inn@2x.png` | 96×91 | 第 1 欄（中間）✅ | 第 2 批（2026-12-29），來源 `sources/buildings2_2026-12-29.jpg` |
| `weapon@2x.png` | 64×80 | 第 1 欄（右）✅ | 同上 |
| `armor@2x.png` | 64×70 | 第 0 欄（左）✅ | 同上 |
| `apothecary@2x.png` | 32×66 | 第 0 欄 ✅ | 同上 |
| `manor@2x.png` | 96×117 | 第 1 欄（中間）✅ | 同上 |
| `training@2x.png` | 96×81 | 第 0 欄（左）✅；L 形，右前那格只有圍籬邊緣伸進去 | 第 3 批（2026-12-29），來源 `sources/buildings3_2026-12-29.jpg` |
| `temple@2x.png` | 96×117 | 第 1 欄（中間）✅；十字形，後排左右兩格空著 | 同上 |
| `tower@2x.png` | 32×97 | 第 0 欄 ✅ | 第 4 批 A（2026-12-29），來源 `sources/buildings4a_2026-12-29.jpg` |
| `well@2x.png` | 32×39 | — | 同上 |
| `depot@2x.png` | 64×73 | 第 0 欄（左）✅ | 同上 |
| `treasury@2x.png` | 64×77 | 第 1 欄（右）✅ | 同上 |
| `civic@2x.png` | 64×72 | 第 0 欄（左）✅ | 同上 |
| `park@2x.png` | 64×74 | 第 0 欄（左）✅ | 第 4 批 B，來源 `sources/buildings4b_2026-12-29.jpg` |
| `farm@2x.png` | 96×84 | 第 0 欄（左）✅ | 同上 |
| `ranch@2x.png` | 96×76 | 第 0 欄（左）✅ | 同上 |
| `store@2x.png` | 64×62 | 第 0 欄（左）✅；佔地只有一格深 | 同上 |

都是通用外觀（`{代號}.png`），還沒有 1～3 級與施工中的圖。

### 每棟要畫的圖

| 檔名 | 用途 | 必要？ |
|---|---|---|
| `{代號}.png` | 通用外觀（沒有等級圖時用這張） | 至少要有這張，或下面三張 |
| `{代號}_lv1.png`、`_lv2.png`、`_lv3.png` | 1～3 級的外觀（越高級越氣派） | 選畫 |
| `{代號}_build.png` | 施工中（鷹架、地基） | 選畫 |
| `construction.png` | 所有建築共用的施工圖，會拉伸到佔地大小 | 選畫 |

例：`tavern_lv1.png`、`tavern_lv2.png`、`tavern_lv3.png`、`tavern_build.png`。

> 晚上窗戶發光、地圖上的「⚒ 生產中」「缺貨」標示、等級點點，遊戲都會自己疊上去，不用畫。

---

## 三、冒險者與領主（`art/units/`）

### 職業

| 職業 | 代號 | 特徵建議 |
|---|---|---|
| 公會長（玩家本人，原本是行商） | `master` | 旅行帽、行商的皮包、長劍 |
| 戰士 | `warrior` | 頭盔、盾、劍 |
| 弓手 | `archer` | 弓、箭筒 |
| 法師 | `mage` | 尖帽、法杖 |
| 牧師 | `priest` | 白袍、權杖 |
| 盜賊 | `rogue` | 兜帽、短刀 |

### 每格大小

- **24×24**。角色本身大約佔 12～16 寬、18～22 高，剩下的空間留給揮武器。
- 腳底在畫面底部中央。

### 動作

| 檔名 | 動作 | 建議格數 | 必要？ |
|---|---|---|---|
| `{代號}_idle.png` | 站著（呼吸、晃動） | 1～2 | **必要** |
| `{代號}_walk.png` | 走路 | 4 | 建議 |
| `{代號}_attack.png` | 攻擊（揮劍、拉弓、施法） | 2～4 | 建議 |
| `{代號}_down.png` | 倒在地上 | 1 | 選畫 |

例：`warrior_idle.png`（48×24，2 格）、`warrior_walk.png`（96×24，4 格）。

- 缺少的動作會用 `idle` 代替；沒有 `down` 時會把 `idle` 轉 90 度躺平。
- 同一職業的冒險者會用同一套圖。想讓大家長得不一樣，可以加**變化版**：在代號後面加 `-2`、`-3`……，例如 `warrior-2_idle.png`、`warrior-2_walk.png`。遊戲會依每個人分配不同版本。

---

### 劇情頭像（`art/portraits/`）

劇情對話框裡的人物頭像，沒有的話會用人物圖的上半身代替。建議 **64×64**（或 `@2x` 的 128×128），面向右邊（領主等人出現在右側時遊戲會自動左右翻轉）。

| 人物 | 檔名 |
|---|---|
| 公會長（主角） | `master.png` |
| 領主艾莉諾 | `noble.png` |
| 提歐（破曉之刃） | `warrior.png`（沿用戰士） |
| 守兵隊長哈爾德 | `knight.png` |
| 流浪鐵匠瑪格 | `smith.png` |
| 金秤商會奧斯瓦德 | `merchant.png` |
| 灰袍旅人（守門人） | `keeper.png` |

之後的章節加入新人物時，會再補進這張表。

## 四、魔物（`art/monsters/`）

### 每格大小

- 一般魔物 **24×24**。
- 首領 **48×48**（畫面上會比較大隻）。
- 一樣全部面向右邊，腳底在畫面底部中央。

### 動作

| 檔名 | 動作 | 建議格數 | 必要？ |
|---|---|---|---|
| `{代號}_idle.png` | 待機 | 1～2 | **必要** |
| `{代號}_walk.png` | 移動 | 2～4 | 建議 |
| `{代號}_attack.png` | 攻擊 | 2～3 | 建議 |

### 清單

| 出沒地點 | 魔物 | 代號 | 首領 | 代號 |
|---|---|---|---|---|
| 哥布林洞窟／南邊草原 | 哥布林、洞穴蝙蝠、大老鼠 | `goblin`、`bat`、`rat` | 哥布林頭目 | `goblin_chief` |
| 迷霧森林／南邊草原後期 | 野狼、毒蘑菇人、森林盜匪 | `wolf`、`mushroom`、`bandit` | 霧中巨熊 | `mist_bear` |
| 廢棄礦坑／東邊森林 | 礦坑蜘蛛、石像鬼、狗頭人 | `spider`、`gargoyle`、`kobold` | 鐵甲蜈蚣 | `iron_centipede` |
| 亡者墓穴／東邊森林後期 | 骷髏兵、食屍鬼、怨靈 | `skeleton`、`ghoul`、`wraith` | 墓穴巫妖 | `lich` |
| 飛龍斷崖／西側荒地 | 鷹身女妖、幼龍、岩石巨人 | `harpy`、`drake`、`rock_golem` | 赤鱗飛龍 | `red_wyvern` |
| 深淵之門 | 深淵惡魔、影之騎士、虛空觸手 | `demon`、`shadow_knight`、`void_tentacle` | 深淵之主 | `abyss_lord` |

共 18 種一般魔物、6 個首領。沒畫的魔物會繼續用目前的圓形小怪。

---

## 五、地面與裝飾（`art/tiles/`）

### 已交圖（2026-12-29，2 倍）

| 檔案 | 內容 | 來源 |
|---|---|---|
| `grass@2x.png` | 城鎮草地 4 種（第 4 種有小紅花），128×32 | ChatGPT 生成，`tools/ArtPreview/gpt_ground_2x.py` 整理 |
| `grass_wild@2x.png` | 城外深色草地 3 種，96×32 | 同上 |
| `dirt@2x.png` | 泥土小路 3 種，96×32 | 同上 |
| `road@2x.png` | 石板路 3 種，96×32 | 同上 |
| `tree@2x.png`、`tree-2@2x.png`、`tree-3@2x.png` | 圓冠樹（27×38、24×33、21×30） | 同上；比規格小，之後可以重畫大一點（建議寬 40～48、高 56～64） |
| `tree_forest@2x.png` | 東邊森林的針葉樹（29×58） | 同上 |
| `rock@2x.png`、`flower@2x.png`、`sign@2x.png` | 石頭、小花、路牌 | 同上 |

還沒有：`meadow`、`forest`、`wastes`（三片野外的地面）、地城的地板與牆。

### 地面（每格 16×16，可以畫好幾種變化排成一列）

一張圖可以並排多格 16×16 的變化版，例如 4 種草地排成 64×16，遊戲會隨機挑來用，地面看起來比較不單調。

| 檔名 | 用途 |
|---|---|
| `grass.png` | 城鎮裡的草地 |
| `grass_wild.png` | 城鎮外圍的深色草地 |
| `road.png` | 城鎮裡的石板路（玩家鋪的路） |
| `dirt.png` | 城外的泥土小路 |
| `meadow.png` | 南邊草原的地面 |
| `forest.png` | 東邊森林的地面 |
| `wastes.png` | 西側荒地的地面 |
| `dungeon0_floor.png` ～ `dungeon5_floor.png` | 六個地城的地板（0 是哥布林洞窟，依序到 5 深淵之門） |
| `dungeon0_wall.png` ～ `dungeon5_wall.png` | 地城上方的牆（每格 16×24，會沿著上緣排一排） |

### 裝飾（單張圖，不是一格一格的）

裝飾的**底部中央**會對準所在格子的底部中央，大小可以超過一格。

| 檔名 | 用途 | 建議大小 |
|---|---|---|
| `tree.png`（可加 `tree-2.png`、`tree-3.png` 變化） | 城外的樹 | 16×24 ～ 24×32 |
| `tree_forest.png` | 東邊森林的樹 | 同上 |
| `rock.png` | 石頭 | 8×8 ～ 16×12 |
| `flower.png` | 小花 | 4×4 ～ 8×8 |
| `sign.png` | 城鎮出口的路牌 | 12×16 |

---

## 六、交圖的建議順序

畫面上最常看到的東西先畫，效果最明顯：

1. **地面**：`grass.png`、`road.png`、`dirt.png`、`tree.png`
2. **建築**：先畫 `guild`、`tavern`、`house`（開局最先看到），再畫其他
3. **冒險者**：六個職業的 `idle` 與 `walk`
4. **草原的魔物**：`goblin`、`bat`、`rat`
5. **地城地板與牆**、其他魔物與首領
6. 最後補攻擊動作、倒地、建築的等級外觀與施工圖

## 七、交圖之後

- Unity 版：圖放進 `unity/Assets/BorderLord/Resources/Art/`（網頁原型則是 `src/lord/art/`），遊戲讀到就自動換上，不需要改其他程式。
- 單一 HTML 檔版本也會把圖片一起包進去，檔案會變大一些，但仍然可以直接打開來玩。
- 如果某張圖尺寸或對齊不對（例如門畫歪了、腳底沒踩在底部），我會告訴你，或直接幫你調整對齊。
- 請使用你自己畫的，或你有權使用的素材。

---

## 八、世界地圖與各國地圖（`art/maps/`，羊皮紙風格）

給第五階段 5d 的王國大地圖用。

**使用者的決定（2026-12-09）**：
1. 國名、地名、城鎮**由遊戲疊上去**，圖上不寫字、不畫城鎮。
2. **先做世界地圖（`world.png`）和艾爾德蘭王國（`kingdom.png`）**，其他國家等劇情走到再做。
3. 國界用**淡淡的墨線**，各國不塗色。

檔名代號與疊字方式見需求單 A-2，優化工作區確認後若有改動會更新這裡。

### 做法

- 底稿是作者的手繪地圖 `tools/storybook/maps/`。主要用 `3_terrain.jpg`（地形＋國界），河流看 `4_water.jpg`，海和迷霧看 `5_sea_mist.jpg`，國名看 `1_factions.jpg`。
- 把手繪圖上傳到 AI 圖片工具（例如 Gemini 的圖片生成，可以「照這張圖改畫」），用下面的提示詞重畫成復古羊皮紙地圖。**海岸線、國界、山和森林的位置要照手繪圖**，提示詞裡要寫清楚。
- **先做世界地圖，再做各國地圖**。各國地圖上傳「世界地圖裁出那一國的部分」＋手繪圖，要求放大、補細節、畫風和世界地圖一樣。
- 生成後記進 `docs/授權紀錄.md`（工具、方案、日期、提示詞）。

### 圖上要不要寫字（已決定：不寫，由遊戲疊字）

| 做法 | 優點 | 缺點 |
|---|---|---|
| **圖上不寫字，名字由遊戲疊上去**（建議） | 中文不會變成亂碼；英文版可以換成英文；地名改了不用重畫；城鎮可以做成可以點的按鈕 | 優化工作區要做「在圖上疊字」，我要提供每個地名的座標 |
| AI 直接在圖上寫字 | 看起來最像真的古地圖 | AI 寫中文常常寫錯字或亂碼；英文版、改名都要重畫 |

建議圖上只畫：海岸線、國界（淡淡的墨線）、山、森林、河、沙漠、瘴氣、迷霧、海浪，以及**簡單的地形生態圖示**；**不畫字、不畫城鎮**。國名、地名、城鎮由遊戲疊上去（可以用羊皮紙風的手寫字型）。

### 規格

| 項目 | 規格 |
|---|---|
| 格式 | PNG，不透明 |
| 尺寸 | **2048×1280**（16:10，和手繪地圖的比例一樣）；各國地圖同尺寸 |
| 畫風 | 不是像素風，是手繪羊皮紙地圖（地圖畫面本來就像一張攤開的地圖，和遊戲裡的像素畫面分開也自然） |
| 上方 | 北 |

### 檔名（等優化工作區確認代號）

| 檔名 | 內容 |
|---|---|
| `world.png` | 整個大陸：五個勢力、守望荒原、銀灣、落日海、北風灣、無主之地、無歸之霧 |
| `kingdom.png` | 艾爾德蘭王國：五個地區、王都、各城鎮位置、索拉河、莫河、蘭河、界河、寒脊山脈 |
| `varen.png`（之後） | 瓦倫王國：三圈城牆的王城、鏡湖、鐵壁山脈 |
| `tricrown.png`（之後） | 三冠共和國：洛文、伊斯塔、卡爾德、灰石山脈、低語森林、千溪平原 |
| `meria.png`（之後） | 梅瑞亞自由聯邦：港區、中區、南區、翠蔭林、金穗平原 |

永夜之地、守望荒原沒有可以去的城鎮，先只出現在世界地圖上。

### 地形生態圖示（所有地圖統一）

用同一套小小的墨線圖示，**不要寫實的鳥瞰圖**：

| 地形 | 畫法 |
|---|---|
| 山脈 | 一排小三角形的山，有陰影線；積雪的山頂留白 |
| 森林 | 一叢一叢的小樹；巨木森林的樹畫大一點、密一點 |
| 草原、平原 | 稀疏的短草線 |
| 農地（雙河平原、金穗平原） | 細細的田畦格紋 |
| 沙漠 | 點描的沙丘弧線 |
| 荒原 | 碎石點、枯草 |
| 河流、湖 | 細的藍灰色墨線；湖用淡藍灰塗 |
| 海 | 淡藍灰的水色＋小波浪線；落日海浪比較大 |
| 永夜之地的瘴氣 | 淡紫色的漩渦紋 |
| 無歸之霧 | 地圖邊緣的白色濃霧，蓋住羊皮紙 |
| 遺跡（潮痕海岸、赤砂沙漠） | 小小的斷柱圖示 |

### 提示詞

每一張都先貼「地圖風格基調」，再接該地圖的描述。**不寫現有遊戲、電影、作品的名字。**

**地圖風格基調**

```
Antique fantasy map on aged parchment, hand-drawn with sepia ink and soft muted watercolor washes. Top-down cartographic view, north at the top. Simple pictorial terrain symbols: small inked triangle mountains with hatching, clusters of tiny trees for forests, short grass strokes for plains, stippled dunes for desert, thin blue-grey rivers, gentle wave lines on the sea. Faint dotted ink lines for borders. Worn edges, subtle stains and creases. No text, no letters, no labels, no city icons, no compass text. 16:10 landscape.
```

**`world.png` 世界地圖**

上傳 `3_terrain.jpg`（必要時加 `4_water.jpg`、`5_sea_mist.jpg`），再貼：

```
[地圖風格基調] Redraw the attached hand-drawn sketch as this map, keeping the exact coastlines, borders and positions of mountains and forests from the sketch.
- Center: a large kingdom wrapped around the northern and eastern shores of a calm inland bay; grassland in the middle, a long grey mountain range along its north edge, dense giant forest in the northeast, red desert in the east.
- Far north strip: a dark land covered in swirling faint purple miasma, separated by a line of grey mountains.
- Between the far north and the west: a small brown barren wasteland with cliffs.
- West: a large country with a north-south grey mountain range in its middle, an old forest in its northwest, many small rivers flowing west into a rough western sea.
- East: a kingdom inland, with a round lake in its center and a mountain range on its east side; a narrow cold bay to its north.
- South, across the inland bay: a federation with forest on its west side and golden farmland in the middle.
- The open sea fills the west and southwest; thick white fog swallows the far west edge, the top edge and the southeast corner of the map.
- A wide empty sandy steppe where the central kingdom, the eastern kingdom and the southern federation meet.
```

**`kingdom.png` 艾爾德蘭王國**

上傳世界地圖裁出王國的部分（範圍：寬 0.40～0.92、高 0.03～0.55，放大成 2048×1280），再貼：

```
[地圖風格基調] A closer regional map of the central kingdom only, same style as the attached world map, more detail. Show neighboring lands only as faded edges.
- North: cold rocky highlands with many small mines and a long snow-capped mountain range along the northern edge; a small creek flows south from the mountains.
- Northeast: a huge humid forest of giant trees, mushrooms and mud, touching a cold bay in the north.
- West: a fertile plain where two rivers meet, covered with farmland strokes.
- Center: a large river flowing from the northern mountains through the middle of the land, south into the calm inland bay.
- South: the warm coast of the inland bay with sunken ancient ruins visible at low tide.
- East: red sand dunes with weathered ruins and one small oasis, extending south into an empty steppe.
- Draw a clear border river on the east side between this kingdom and its eastern neighbor.
- Draw faint dotted lines dividing the kingdom into five regions (north highlands, northeast forest, west plain, south coast, east desert), lighter than the national border.
- For this map only, draw small pictorial town icons, still without any text: a walled castle city in the center on the big river; a small mining town below the northern mountains beside a creek; a few tiny mining huts on the mountain ridge; a village among the giant trees in the northeast forest; a market town where two rivers meet in the west; a harbor town with ships on the south coast of the bay; a small oasis town with palm trees in the east desert.
```

> 王國地圖和世界地圖不同（使用者 2026-12-09 決定）：**畫城鎮插圖和五個地區的淡界線**，但一樣不寫字。城鎮座標照 AI 畫出來的插圖位置校正；遊戲在王國地圖上只疊城鎮名字，可以點的範圍對準插圖，不另外畫紅點（需求 A-2）。王國地圖的城鎮座標寫在 `regions.json` 的 `kx`、`ky`（兩個一起填，不在王國地圖上的城鎮不寫），對準插圖中心；插圖太大時放在插圖下緣附近，名字才不會壓在插圖上。王國地圖的地區名寫在 `map_labels.json`，`"map": "kingdom"`。道路的中途點寫在 `regions.json` 的 `routes[]`：`via`（世界地圖）、`kVia`（王國地圖），格式 `[[x, y], …]`，從 a 往 b 的順序；世界地圖的道路照 `via` 畫成折線，王國地圖不畫道路，但商隊沿 `kVia` 走，所以 `kVia` 要沿著圖上畫好的路描。貼風格基調時，把其中的「no city icons,」刪掉，免得和城鎮插圖衝突。

**`varen.png` 瓦倫王國**

```
[地圖風格基調] A regional map of an inland eastern kingdom, same style as the attached world map. A calm round lake in the center with a walled capital site beside it (draw three concentric faint wall rings, no buildings in detail). A tall iron-grey mountain range along the east. Grassland and small farms elsewhere. A border river on the west side, a narrow cold bay to the north, an empty sandy steppe to the southwest, misty hills and forests in the southeast fading into white fog.
```

**`tricrown.png` 三冠共和國**

```
[地圖風格基調] A regional map of a western country made of three realms, same style as the attached world map. A north-south grey mountain range rich in mines runs through the middle. West of the mountains: plains with many small rivers flowing west into a rough sea with big waves, and an old whispering forest in the northwest. East of the mountains: a northern realm with stone walls facing a brown barren wasteland and cliffs to the north, and a southern realm along the shore of the calm inland bay. Faint dotted lines divide the three realms.
```

**`meria.png` 梅瑞亞自由聯邦**

```
[地圖風格基調] A regional map of a southern federation, same style as the attached world map. Its northern coast faces the calm inland bay with harbors. A warm rainy green forest on the west side. Wide golden wheat plains between the central and southern districts. Rivers and open grassland fading south. Faint dotted lines divide three districts: a harbor district along the north coast, a central district, and a southern farmland district.
```

### 交圖之後

- 我會檢查尺寸、比例、有沒有多出文字，並對照手繪圖檢查國界與海岸線。
- 我會量出每個地名在圖上的位置（以圖的寬高為 1 的比例座標，左上是 0,0），寫進下面兩個檔案（需求 A-2，優化工作區 2026-12-09 確認）：
  - **城鎮**：`Resources/Data/regions.json` 的 `towns[].x`、`y`（優化工作區已照手繪城鎮圖暫定，圖做好後由我校正）；道路在同一檔的 `routes`。
  - **城鎮以外的字**（國名、地區名、山河海）：`Resources/Data/map_labels.json`，格式 `{"labels": [{"id", "name", "map": "world"／"kingdom", "kind": "country"／"region"／"landmark"／"sea", "x", "y", "size"（可省略）}]}`。
- **地圖字型**（使用者 2026-12-09 選定）：霞鶩文楷 TC，SIL OFL 1.1。檔案 `Resources/Fonts/LXGWWenKaiTC-Map.ttf` 只含地圖用到的字，由 `tools/fonts/make_map_font.py` 從 `regions.json`、`map_labels.json` 與預留的地名產生；**新增地名後要重新執行**，不然新字會顯示不出來。授權全文 `Resources/Fonts/LXGWWenKaiTC-OFL.txt` 要跟著遊戲打包。
- **`world.png` 已交圖（2026-12-09）**：`map_labels.json`（世界地圖 23 個地名）與 `regions.json` 的城鎮座標已照這張圖校正。圖上看不出「界河」，所以世界地圖先不標界河；**`kingdom.png` 已交圖（2026-12-09）**：七座城鎮的 `kx`、`ky` 對準插圖（放在插圖下緣附近），王國地圖 13 個地名寫在 `map_labels.json`（`"map": "kingdom"`）。圖上雙河平原還有一座沒有名字的小村、潮痕海岸有一小片綠洲，當作裝飾。
