// 輸出預覽圖：城鎮全景（含建築與人物）、建築各等級、人物、魔物、練怪區、地城、介面框與圖示。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BorderLord.App;
using BorderLord.Core;
using UnityEngine;

static class Program
{
    static void Main(string[] args)
    {
        string dir = args.Length > 0 ? args[0] : "preview";
        Directory.CreateDirectory(dir);
        string Out(string n) => Path.Combine(dir, n);

        // 城鎮：用機器人找位置把每種建築各蓋一棟
        var g = G.NewGame(7);
        foreach (var id in Data.BuildingList)
        {
            if (id == Data.Guild) continue;
            var spot = Bot.FindSpot(g, id);
            if (spot == null) continue;
            g.Buildings.Add(new Placed { Uid = g.NextUid++, Id = id, X = spot.Value.X, Y = spot.Value.Y, Lv = 1 + g.Buildings.Count % 3 });
        }
        var town = PixArt.TownGround();
        var guild = g.Buildings[0];
        var door = World.DoorOf(guild);
        for (int y = door.Y; y <= 19; y++) town.Blit(PixArt.Road(y % 4), door.X * 16, y * 16);
        foreach (var b in g.Buildings.OrderBy(b => b.Y + World.ShapeOf(b.Id).H))
        {
            var s = World.ShapeOf(b.Id);
            var img = PixArt.Building(b.Id, b.Lv);
            town.Blit(img, b.X * 16, (b.Y + s.H) * 16 - img.H);
        }
        string[] cls = { Data.Master, Data.Warrior, Data.Archer, Data.Mage, Data.Priest, Data.Rogue, "noble" };
        for (int i = 0; i < cls.Length; i++)
        {
            var p = PixArt.Person(cls[i], i, i % 2 == 0 ? Pose.Idle : Pose.Step);
            town.Blit(p, (6 + i * 2) * 16 - 4, 17 * 16 - 16);
        }
        Png.Save(town, Out("town.png"), 3);
        // 劇情頭像（和遊戲裡對話框的頭像一樣的裁切）
        foreach (var look in new[] { Data.Master, "noble", Data.Warrior, "knight", "smith", "merchant", "keeper", "veteran" })
        {
            var full = PixArt.Person(look, look == "noble" ? 2 : look == "veteran" ? 5 : 0, Pose.Idle);
            var crop = new Pix(20, 19);
            for (int y = 0; y < crop.H; y++)
                for (int x = 0; x < crop.W; x++) crop.Set(x, y, full.Get(x + 2, y + 1));
            Png.Save(crop, Out($"portrait_{look}.png"), 8);
        }
        // 擴建後的城鎮地面（電腦版）
        for (int lv = 1; lv <= World.MaxExpand; lv++) Png.Save(PixArt.TownGround(lv), Out($"town_expand{lv}.png"), 2);

        // 建築：每棟工地、1～3 級
        int bw = 0;
        foreach (var id in Data.BuildingList) bw += World.ShapeOf(id).W * 16 + 8;
        var bsheet = new Pix(bw + 8, 4 * (3 * 16 + PixArt.Overhang + 8) + 8);
        bsheet.Rect(0, 0, bsheet.W, bsheet.H, Pix.C("#78ab55"));
        int bx = 8;
        foreach (var id in Data.BuildingList)
        {
            var s = World.ShapeOf(id);
            for (int lv = 0; lv <= 3; lv++)
            {
                var img = PixArt.Building(id, lv);
                int rowBottom = 8 + (lv + 1) * (3 * 16 + PixArt.Overhang + 8) - 8;
                bsheet.Blit(img, bx, rowBottom - img.H);
            }
            bx += s.W * 16 + 8;
        }
        Png.Save(bsheet, Out("buildings.png"), 4);

        // 人物
        var people = new Pix(cls.Length * 26 + 4, 4 * 28 + 4);
        people.Rect(0, 0, people.W, people.H, Pix.C("#78ab55"));
        for (int i = 0; i < cls.Length; i++)
            for (int k = 0; k < 4; k++) people.Blit(PixArt.Person(cls[i], i + 1, (Pose)k), 2 + i * 26, 2 + k * 28);
        Png.Save(people, Out("people.png"), 6);

        // 魔物
        var slugs = Data.MonsterSlug.Values.ToList();
        var mon = new Pix(6 * 44 + 4, (slugs.Count / 6) * 2 * 44 + 4);
        mon.Rect(0, 0, mon.W, mon.H, Pix.C("#5f4c3a"));
        for (int i = 0; i < slugs.Count; i++)
        {
            bool boss = i % 4 == 3;
            for (int fr = 0; fr < 2; fr++)
                mon.Blit(PixArt.Monster(slugs[i], 5, boss, fr), 2 + (i % 6) * 44, 2 + ((i / 6) * 2 + fr) * 44);
        }
        Png.Save(mon, Out("monsters.png"), 4);

        foreach (var f in Data.FieldList) Png.Save(PixArt.FieldGround(f), Out($"field_{f}.png"), 2);
        for (int d = 0; d < 6; d += 5) Png.Save(PixArt.DungeonGround(d), Out($"dungeon{d}.png"), 3);
        var roads = new Pix(64, 32);
        for (int i = 0; i < 8; i++) roads.Blit(PixArt.Road(i % 4), (i % 4) * 16, (i / 4) * 16);
        Png.Save(roads, Out("roads.png"), 8);

        // 介面
        Png.Save(UiArt.Board().Pix, Out("ui_board.png"));
        Png.Save(UiArt.WoodFrame().Pix, Out("ui_wood.png"));
        Png.Save(UiArt.Plank().Pix, Out("ui_plank.png"));
        Png.Save(UiArt.Card(false).Pix, Out("ui_card.png"));
        Png.Save(UiArt.Card(true).Pix, Out("ui_card_sel.png"));
        foreach (UiArt.ButtonStyle st in Enum.GetValues(typeof(UiArt.ButtonStyle))) Png.Save(UiArt.Button(st).Pix, Out($"ui_btn_{st}.png"));
        Png.Save(UiArt.Track().Pix, Out("ui_track.png"));
        Png.Save(UiArt.BarFill().Pix, Out("ui_fill.png"));
        Png.Save(UiArt.Badge(), Out("ui_badge.png"));
        Png.Save(UiArt.Divider().Pix, Out("ui_divider.png"));
        Png.Save(UiArt.Glow(), Out("ui_glow.png"));
        var names = UiArt.IconNames.Concat(new[] { "right" }).ToList();
        foreach (var n in names) Png.Save(UiArt.Icon(n), Out($"icon_{n}.png"), 4);
        var sheet = new Pix(names.Count * 14, 14);
        for (int i = 0; i < names.Count; i++) sheet.Blit(UiArt.Icon(names[i]), i * 14 + 1, 1);
        Png.Save(sheet, Out("icons.png"), 5);
        Console.WriteLine("預覽圖輸出到 " + Path.GetFullPath(dir));
    }
}
