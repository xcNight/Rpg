// 大地圖上的地名（國名、地區名、山河海）：Resources/Data/map_labels.json，由美術音樂工作區維護（需求 A-2）。
// 城鎮的位置不在這裡，在 regions.json 的 x、y。座標都是以圖寬高為 1 的比例，左上是 0,0。
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace BorderLord.Core
{
    public sealed class MapLabel
    {
        public string Id, Name;
        /// <summary>哪張圖：world 世界地圖、kingdom 王國地圖……</summary>
        public string Map = "world";
        /// <summary>country 國名、region 地區、landmark 地標、sea 海</summary>
        public string Kind = "region";
        public double X, Y;
        /// <summary>字的大小：large、normal（省略）、small</summary>
        public string Size;
    }

    public sealed class MapLabelData
    {
        public List<MapLabel> Labels = new List<MapLabel>();
    }

    public static class MapData
    {
        public static MapLabelData Data { get; private set; } = new MapLabelData();
        public static readonly string[] Kinds = { "country", "region", "landmark", "sea" };

        public static void Load(string json)
        {
            var d = JsonConvert.DeserializeObject<MapLabelData>(json, new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error,
                ContractResolver = new Newtonsoft.Json.Serialization.DefaultContractResolver { NamingStrategy = new Newtonsoft.Json.Serialization.CamelCaseNamingStrategy() },
            });
            var err = Validate(d);
            if (err.Count > 0) throw new FormatException("地名資料有錯：\n" + string.Join("\n", err));
            Data = d;
        }

        public static List<string> Validate(MapLabelData d)
        {
            var err = new List<string>();
            foreach (var x in d.Labels.GroupBy(l => l.Id).Where(x => x.Count() > 1)) err.Add($"地名代號重複：{x.Key}");
            foreach (var l in d.Labels)
            {
                if (string.IsNullOrWhiteSpace(l.Name)) err.Add($"地名 {l.Id} 沒有名字");
                if (!Kinds.Contains(l.Kind)) err.Add($"地名 {l.Id} 的種類 {l.Kind} 不認得");
                if (l.X < 0 || l.X > 1 || l.Y < 0 || l.Y > 1) err.Add($"地名 {l.Id} 的位置要在 0～1");
                if (l.Size != null && l.Size != "large" && l.Size != "small") err.Add($"地名 {l.Id} 的大小 {l.Size} 不認得（large、small 或省略）");
            }
            return err;
        }

        public static IEnumerable<MapLabel> On(string map) => Data.Labels.Where(l => l.Map == map);
    }
}
