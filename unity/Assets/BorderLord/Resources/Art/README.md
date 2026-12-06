# 自製美術圖放這裡

依照 `docs/lord-art.md` 的資料夾結構與檔名放圖：

```
Art/
├── buildings/   例：tavern_lv1.png、tavern_build.png、house@2x.png
├── units/       例：warrior_idle.png、warrior_walk.png
├── monsters/    例：goblin_idle.png
└── tiles/       例：grass.png、road.png、tree.png、dungeon0_floor.png
```

- 放進來的 PNG 會自動設定成像素風格式（見 `Editor/ArtImporter.cs`）。
- 沒有圖的部分，遊戲會繼續用程式畫的佔位圖案，可以分批換。
