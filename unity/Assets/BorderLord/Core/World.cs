// 世界的幾何：城鎮地圖、建築形狀與放置規則、通往練怪區與地城的小路、尋路。
// 座標以「格」為單位；一格在畫面上是 World.TileSize 個單位（和網頁版一樣是 16）。由網頁版 world.ts 移植。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public struct Tile : IEquatable<Tile>
    {
        public int X, Y;
        public Tile(int x, int y)
        {
            X = x;
            Y = y;
        }
        public bool Equals(Tile o) => X == o.X && Y == o.Y;
        public override bool Equals(object o) => o is Tile t && Equals(t);
        public override int GetHashCode() => X * 397 ^ Y;
        public override string ToString() => $"({X},{Y})";
    }

    public sealed class Placed
    {
        public int Uid;
        public string Id;
        public int X, Y;
        public int Lv;
        /// <summary>還要幾天才蓋好（升級中也算）；0 代表可以使用</summary>
        public int Building;
        /// <summary>誰的建築：guild（玩家的公會）或 lord（領主）</summary>
        public string Owner = Data.OwnerGuild;
        /// <summary>公會已經把這塊地買下來（不用付租金，改付地產稅）</summary>
        public bool OwnLand;
    }

    public sealed class Footprint
    {
        public List<Tile> Cells;
        public Tile Door;
        public int W, H;
    }

    public sealed class WalkGrid
    {
        public int W, H;
        /// <summary>0 不能走，其餘是移動成本</summary>
        public float[] Cost;
    }

    public static class World
    {
        public const int TileSize = 16;

        // ── 城鎮地圖 ──
        public const int TownW = 30, TownH = 22;
        /// <summary>可以蓋建築與鋪路的範圍（含）：還沒擴建時</summary>
        public const int X0 = 5, Y0 = 3, X1 = 24, Y1 = 18;
        /// <summary>地圖最多擴建幾次（電腦版：城鎮規模變成「鎮」「城」時城牆各往外推一格）</summary>
        public const int MaxExpand = 2;

        /// <summary>擴建 lv 次之後能蓋的範圍（含）。地圖本身（TownW×TownH）不變，只是城牆往外推</summary>
        public static (int x0, int y0, int x1, int y1) Bounds(int lv)
        {
            lv = Math.Max(0, Math.Min(MaxExpand, lv));
            return (X0 - lv, Y0 - lv, X1 + lv, Y1 + lv);
        }

        public sealed class Exit
        {
            public Tile Edge;
            public List<Tile> Path;
        }

        /// <summary>城鎮的出口：gate（南門，往地城）、south（南邊的小路，往草原）、east、north、west（往練怪區）</summary>
        public static readonly Dictionary<string, Exit> Exits = new Dictionary<string, Exit>
        {
            ["gate"] = new Exit { Edge = new Tile(15, TownH - 1), Path = Line(new Tile(15, Y1 + 1), new Tile(15, TownH - 1)) },
            ["east"] = new Exit { Edge = new Tile(TownW - 1, 11), Path = Line(new Tile(X1 + 1, 11), new Tile(TownW - 1, 11)) },
            ["north"] = new Exit { Edge = new Tile(11, 0), Path = Line(new Tile(11, 0), new Tile(11, Y0 - 1)) },
            ["south"] = new Exit { Edge = new Tile(8, TownH - 1), Path = Line(new Tile(8, Y1 + 1), new Tile(8, TownH - 1)) },
            ["west"] = new Exit { Edge = new Tile(0, 12), Path = Line(new Tile(0, 12), new Tile(X0 - 1, 12)) },
        };

        static List<Tile> Line(Tile a, Tile b)
        {
            var o = new List<Tile>();
            for (int y = Math.Min(a.Y, b.Y); y <= Math.Max(a.Y, b.Y); y++)
                for (int x = Math.Min(a.X, b.X); x <= Math.Max(a.X, b.X); x++) o.Add(new Tile(x, y));
            return o;
        }

        public static bool InTown(int x, int y, int lv = 0)
        {
            var (x0, y0, x1, y1) = Bounds(lv);
            return x >= x0 && x <= x1 && y >= y0 && y <= y1;
        }
        public static bool IsExitPath(int x, int y) => Exits.Values.Any(e => e.Path.Any(t => t.X == x && t.Y == y));
        public static int TileIndex(int x, int y) => y * TownW + x;

        /// <summary>開局的道路：連接四個出口的十字大街</summary>
        public static List<int> StartingRoads()
        {
            var o = new List<int>();
            for (int x = X0; x <= X1; x++) o.Add(TileIndex(x, 11));
            for (int y = Y0; y <= Y1; y++) o.Add(TileIndex(15, y));
            for (int y = 11; y <= 12; y++) o.Add(TileIndex(X0, y));
            for (int y = Y0; y <= 11; y++) o.Add(TileIndex(11, y));
            for (int y = 11; y <= Y1; y++) o.Add(TileIndex(8, y));
            return o.Distinct().OrderBy(i => i).ToList();
        }

        // ── 建築形狀 ──
        static readonly Dictionary<string, Footprint> shapeCache = new Dictionary<string, Footprint>();
        public static Footprint ShapeOf(string id)
        {
            if (shapeCache.TryGetValue(id, out var f)) return f;
            var rows = Data.Buildings[id].Shape;
            var cells = new List<Tile>();
            var door = new Tile(0, rows.Length);
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                {
                    if (rows[y][x] == '#') cells.Add(new Tile(x, y));
                    if (rows[y][x] == 'D') door = new Tile(x, y);
                }
            f = new Footprint { Cells = cells, Door = door, W = cells.Max(c => c.X) + 1, H = cells.Max(c => c.Y) + 1 };
            shapeCache[id] = f;
            return f;
        }

        /// <summary>放在 (x, y)（左上角）時佔的格子與門口</summary>
        public static (List<Tile> cells, Tile door) PlacedCells(string id, int x, int y)
        {
            var s = ShapeOf(id);
            return (s.Cells.Select(c => new Tile(x + c.X, y + c.Y)).ToList(), new Tile(x + s.Door.X, y + s.Door.Y));
        }

        public static Tile DoorOf(Placed b) => PlacedCells(b.Id, b.X, b.Y).door;

        /// <summary>每一格被哪棟建築佔（uid），0 是空地</summary>
        public static int[] Occupancy(IEnumerable<Placed> buildings)
        {
            var occ = new int[TownW * TownH];
            foreach (var b in buildings)
                foreach (var c in PlacedCells(b.Id, b.X, b.Y).cells)
                    if (c.X >= 0 && c.Y >= 0 && c.X < TownW && c.Y < TownH) occ[TileIndex(c.X, c.Y)] = b.Uid;
            return occ;
        }

        /// <summary>能不能放：null 代表可以，否則是原因</summary>
        public static string WhyNotPlace(List<Placed> buildings, string id, int x, int y, int lv = 0)
        {
            var (cells, door) = PlacedCells(id, x, y);
            if (cells.Any(c => !InTown(c.X, c.Y, lv))) return "超出城鎮範圍";
            // 擴建後，出入城的小路有一段在城牆內，不能蓋在上面
            if (cells.Any(c => IsExitPath(c.X, c.Y))) return "會擋住出入城的路";
            if (!InTown(door.X, door.Y, lv) && !IsExitPath(door.X, door.Y)) return "門口在城外";
            var occ = Occupancy(buildings);
            if (cells.Any(c => occ[TileIndex(c.X, c.Y)] != 0)) return "和其他建築重疊";
            if (occ[TileIndex(door.X, door.Y)] != 0) return "門口被擋住了";
            // 不能擋住別人的門口
            var mine = new HashSet<int>(cells.Select(c => TileIndex(c.X, c.Y)));
            foreach (var b in buildings)
            {
                var d = DoorOf(b);
                if (mine.Contains(TileIndex(d.X, d.Y))) return "會擋住其他建築的門口";
            }
            return null;
        }

        // ── 尋路（Dijkstra：路上比草地快，所以會偏好走路） ──
        public const float RoadCostWalk = 1f;
        public const float GrassCostWalk = 1.7f;

        public static WalkGrid TownGrid(List<Placed> buildings, List<int> roads, int lv = 0)
        {
            var cost = new float[TownW * TownH];
            var occ = Occupancy(buildings);
            var road = new HashSet<int>(roads);
            for (int y = 0; y < TownH; y++)
                for (int x = 0; x < TownW; x++)
                {
                    int i = TileIndex(x, y);
                    if (IsExitPath(x, y)) cost[i] = RoadCostWalk;
                    else if (InTown(x, y, lv) && occ[i] == 0) cost[i] = road.Contains(i) ? RoadCostWalk : GrassCostWalk;
                }
            return new WalkGrid { W = TownW, H = TownH, Cost = cost };
        }

        /// <summary>全部可以走、成本 1 的開闊場地（練怪區、地城）</summary>
        public static WalkGrid OpenGrid(int w, int h)
        {
            var cost = new float[w * h];
            for (int i = 0; i < cost.Length; i++) cost[i] = 1;
            return new WalkGrid { W = w, H = h, Cost = cost };
        }

        public static List<Tile> FindPath(WalkGrid grid, Tile from, Tile to)
        {
            int w = grid.W, h = grid.H, n = w * h;
            var cost = grid.Cost;
            Tile Clamp(Tile t) => new Tile(Math.Max(0, Math.Min(w - 1, t.X)), Math.Max(0, Math.Min(h - 1, t.Y)));
            var a = Clamp(from);
            var b = Clamp(to);
            int start = a.Y * w + a.X, goal = b.Y * w + b.X;
            if (start == goal) return new List<Tile>();
            var dist = new float[n];
            for (int i = 0; i < n; i++) dist[i] = float.PositiveInfinity;
            var prev = new int[n];
            for (int i = 0; i < n; i++) prev[i] = -1;
            dist[start] = 0;
            // 二元堆積
            var heap = new List<int> { start };
            void Push(int i)
            {
                heap.Add(i);
                int c = heap.Count - 1;
                while (c > 0)
                {
                    int p = (c - 1) >> 1;
                    if (dist[heap[p]] <= dist[heap[c]]) break;
                    (heap[p], heap[c]) = (heap[c], heap[p]);
                    c = p;
                }
            }
            int Pop()
            {
                int top = heap[0];
                int last = heap[heap.Count - 1];
                heap.RemoveAt(heap.Count - 1);
                if (heap.Count > 0)
                {
                    heap[0] = last;
                    int c = 0;
                    for (;;)
                    {
                        int l = 2 * c + 1, r = l + 1, m = c;
                        if (l < heap.Count && dist[heap[l]] < dist[heap[m]]) m = l;
                        if (r < heap.Count && dist[heap[r]] < dist[heap[m]]) m = r;
                        if (m == c) break;
                        (heap[m], heap[c]) = (heap[c], heap[m]);
                        c = m;
                    }
                }
                return top;
            }
            var seen = new bool[n];
            while (heap.Count > 0)
            {
                int cur = Pop();
                if (seen[cur]) continue;
                seen[cur] = true;
                if (cur == goal) break;
                int cx = cur % w, cy = cur / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + (k == 0 ? 1 : k == 1 ? -1 : 0);
                    int ny = cy + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int ni = ny * w + nx;
                    // 目的地就算不能走（例如站在建築邊）也允許抵達
                    float c = cost[ni] != 0 ? cost[ni] : (ni == goal ? 1 : 0);
                    if (c == 0 || seen[ni]) continue;
                    float d = dist[cur] + c;
                    if (d < dist[ni])
                    {
                        dist[ni] = d;
                        prev[ni] = cur;
                        Push(ni);
                    }
                }
            }
            if (prev[goal] == -1) return new List<Tile>();
            var path = new List<Tile>();
            for (int c = goal; c != start; c = prev[c]) path.Add(new Tile(c % w, c / w));
            path.Reverse();
            return path;
        }

        // ── 練怪區與地城的場地 ──
        public const int FieldW = 26, FieldH = 16;
        /// <summary>練怪區的入口：在靠城鎮那一側的邊緣</summary>
        public static Tile FieldEntrance(string f)
        {
            var exit = Data.Fields[f].Exit;
            if (exit == "east") return new Tile(0, 8);
            if (exit == "west") return new Tile(FieldW - 1, 8);
            if (exit == "south") return new Tile(13, 0);
            return new Tile(13, FieldH - 1);
        }
        public const int ArenaW = 18, ArenaH = 10;
    }
}
