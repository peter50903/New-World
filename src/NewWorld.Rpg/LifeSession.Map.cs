using WorldSimulation.Core.World;
using WorldSimulation.Core.World.Demo;

namespace NewWorld.Rpg;

/// <summary>介-18：地圖上的一座聚落（等級 0＝營地…；Realm＝所屬國度，獨立的聚落＝0）。</summary>
public sealed record WorldMapSite(int Id, string Name, int Column, int Row, int Tier, int Realm, bool Capital);

/// <summary>介-18：地圖圖例的一個國度（兩座聚落以上才算）。</summary>
public sealed record WorldMapRealm(int Id, string Name, int Settlements, bool Mine);

/// <summary>
/// 介-18：畫世界地圖需要的資料。Terrain 每格一個：0 海或湖、1 草原、2 森林、3 丘陵、4 河；
/// Province＝這一格是哪座聚落的領地（0＝荒野）；Realm＝這一格屬於哪個國度（0＝不屬於任何國度）。
/// </summary>
public sealed record WorldMapData(
    int Columns,
    int Rows,
    byte[] Terrain,
    int[] Province,
    int[] Realm,
    IReadOnlyList<WorldMapSite> Sites,
    IReadOnlyList<WorldMapRealm> Realms,
    int HereColumn,
    int HereRow)
{
    public const byte Sea = 0, Grassland = 1, Forest = 2, Hills = 3, River = 4;

    public int Index(int column, int row) => row * Columns + column;
}

public sealed partial class LifeSession
{
    /// <summary>
    /// 介-18：世界地圖——地形、每座聚落的領地（歷史引擎的省份）、國度的勢力範圍、聚落與你的位置。
    /// 要算省份，介面在背景執行緒呼叫（和史書一樣，世界推進要等它）。
    /// </summary>
    public WorldMapData WorldMap()
    {
        var w = World;
        var map = w.Map;
        var columns = map.Columns;
        var rows = map.Rows;
        var living = w.Sites.Settlements.Where(s => !s.IsRuin && w.SettlementPopulation(s.Id) > 0).ToList();
        var provinces = DemoProvinceMap.Compute(map, living, w.Territory(), id => w.ChronicleOf(id).Tier);

        var liege = w.Realms().Liege;
        int Top(int id)
        {
            for (var guard = 0; guard < 64 && liege.TryGetValue(id, out var up); guard++)
                id = up;
            return id;
        }
        var top = living.ToDictionary(s => s.Id, s => Top(s.Id));
        var size = top.Values.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        int RealmOf(int settlement) => top.TryGetValue(settlement, out var t) && size[t] > 1 ? t : 0;

        var terrain = new byte[columns * rows];
        var province = new int[columns * rows];
        var realm = new int[columns * rows];
        foreach (var cell in map.Cells)
        {
            var i = cell.Row * columns + cell.Column;
            terrain[i] = DemoProvinceMap.IsRiver(cell) ? WorldMapData.River : cell.Terrain switch
            {
                DemoTerrain.Water => WorldMapData.Sea,
                DemoTerrain.Forest => WorldMapData.Forest,
                DemoTerrain.Hills => WorldMapData.Hills,
                _ => WorldMapData.Grassland,
            };
            var owner = provinces.ProvinceAt(cell.Column, cell.Row);
            province[i] = owner;
            realm[i] = owner == DemoProvinceMap.Wild ? 0 : RealmOf(owner);
        }

        var mine = RealmOf(Here);
        var sites = living.Select(s => new WorldMapSite(s.Id, s.Name, s.Column, s.Row, (int)w.ChronicleOf(s.Id).Tier, RealmOf(s.Id),
            RealmOf(s.Id) == s.Id)).ToArray();
        var realms = size.Where(kv => kv.Value > 1)
            .Select(kv => new WorldMapRealm(kv.Key, Places.NameOf(w, kv.Key), kv.Value, kv.Key == mine))
            .OrderByDescending(r => r.Settlements).ThenBy(r => r.Id).ToArray();
        var here = living.FirstOrDefault(s => s.Id == Here) ?? w.Sites.Settlements.FirstOrDefault(s => s.Id == Here);
        return new WorldMapData(columns, rows, terrain, province, realm, sites, realms, here?.Column ?? -1, here?.Row ?? -1);
    }
}
