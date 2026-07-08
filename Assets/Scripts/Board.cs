using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// HexGrid와 IHexPathLayout을 조합해 Unity 씬에 타일을 배치하는 MonoBehaviour입니다.
///
/// 이 클래스는 "무엇을 만들지(HexGrid, IHexPathLayout)"는 직접 알지 않고
/// 두 객체에 위임만 합니다. 덕분에 경로 형태를 바꿔도 이 파일은 수정할 필요가 없습니다.
///
/// 경로를 교체하려면:
///   Awake()에서 new DefaultHexPathLayout(...) 대신 다른 IHexPathLayout 구현체를 넣으세요.
/// </summary>
public class Board : MonoBehaviour
{
    // ── Inspector 노출 필드 ────────────────────────────────────────────────────

    [Header("Prefabs")]
    // 적이 지나가는 경로 타일 프리팹. 이 메시 X 폭으로 헥스 크기를 자동 계산합니다.
    [SerializeField] private GameObject _pathTilePrefab;
    // 포탑을 설치할 수 있는 타일 프리팹.
    [SerializeField] private GameObject _turretTilePrefab;

    [Header("Grid")]
    // 맵의 링 수. rings=5 → 총 91개 타일, rings=3 → 37개.
    [SerializeField] private int _rings = 5;
    // 웨이포인트 V0~V5가 놓일 링 번호. _rings보다 작거나 같아야 합니다.
    [SerializeField] private int _waypointRing = 4;

    [Header("Size")]
    // true: 프리팹 메시로 크기 자동 계산 / false: 아래 manualSize 사용.
    [SerializeField] private bool _useAutoSize = true;
    [SerializeField] private float _manualSize = 1f;

    // ── 내부 객체 ─────────────────────────────────────────────────────────────

    // 좌표 수학 + 타일 저장을 담당하는 핵심 객체입니다.
    private HexGrid _grid;

    // 어떤 경로를 그릴지 결정하는 객체입니다. 교체하면 경로 형태가 바뀝니다.
    private IHexPathLayout _pathLayout;

    // ── 생명주기 ──────────────────────────────────────────────────────────────

    private void Awake()
    {
        // 경로 레이아웃을 먼저 만들고, 크기를 감지한 뒤 그리드를 생성합니다.
        // 다른 경로가 필요하다면 여기서 구현체를 교체하세요.
        _pathLayout = new DefaultHexPathLayout(_waypointRing);
        _grid       = new HexGrid(DetectSize());
        BuildGrid();
    }

    // ── 크기 계산 ─────────────────────────────────────────────────────────────

    /// <summary>
    /// 프리팹 크기를 다시 감지하고 그리드를 재생성합니다.
    /// 런타임 중 프리팹이 바뀌었거나 Inspector 값을 수정한 뒤 호출하세요.
    /// </summary>
    public void RecalculateSize()
    {
        _grid = new HexGrid(DetectSize());
        BuildGrid();
    }

    // pathTilePrefab 메시 X 폭으로 size를 계산합니다.
    // Pointy-top 헥스: 좌우 폭(flat-to-flat) = size × √3  →  size = 폭 ÷ √3
    private float DetectSize()
    {
        if (!_useAutoSize) return _manualSize;

        float pathWidth = MeasurePrefabWidth(_pathTilePrefab);
        if (pathWidth <= 0f)
        {
            Debug.LogWarning("Board: pathTilePrefab에서 MeshFilter를 찾을 수 없습니다. manualSize로 대체합니다.");
            return _manualSize;
        }

        float turretWidth = MeasurePrefabWidth(_turretTilePrefab);
        if (turretWidth > 0f && Mathf.Abs(pathWidth - turretWidth) > 0.001f)
            Debug.LogWarning($"Board: 두 프리팹의 크기가 다릅니다. path={pathWidth:F4}, turret={turretWidth:F4}");

        return pathWidth / Mathf.Sqrt(3f);
    }

    // 프리팹을 씬에 올리지 않고 sharedMesh를 직접 읽어 X 폭을 측정합니다.
    // lossyScale을 곱해 Transform의 Scale이 반영된 실제 월드 크기를 구합니다.
    private float MeasurePrefabWidth(GameObject prefab)
    {
        if (prefab == null) return 0f;
        float maxX = 0f;
        foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            float w = mf.sharedMesh.bounds.size.x * Mathf.Abs(mf.transform.lossyScale.x);
            if (w > maxX) maxX = w;
        }
        return maxX;
    }

    // ── 그리드 생성 ───────────────────────────────────────────────────────────

    // 이전 타일을 제거하고, 경로를 계산한 뒤 새 타일을 배치합니다.
    // rings나 _pathLayout이 바뀐 뒤 이 메서드를 호출하면 맵이 재구성됩니다.
    private void BuildGrid()
    {
        // 이전 GameObject 정리 후 그리드 초기화
        foreach (var tile in _grid.AllTiles)
            if (tile.TileObject != null) Destroy(tile.TileObject);
        _grid.Clear();

        var pathSet    = _pathLayout.BuildPathSet(_grid);
        var waypointSet = new HashSet<Vector2Int>((IEnumerable<Vector2Int>)_pathLayout.GetWaypointCoords());
        var startCoord  = _pathLayout.GetStartCoord();

        // q를 -rings~rings로 순회하고, r 범위를 clamp해 육각형 모양을 만듭니다.
        for (int q = -_rings; q <= _rings; q++)
        {
            int rMin = Mathf.Max(-_rings, -q - _rings);
            int rMax = Mathf.Min(_rings,  -q + _rings);
            for (int ri = rMin; ri <= rMax; ri++)
            {
                var coord  = new Vector2Int(q, ri);
                bool isPath = pathSet.Contains(coord);

                var tile = new HexTile
                {
                    Coord      = coord,
                    Type       = isPath ? TileType.Path : TileType.Turret,
                    IsWaypoint = waypointSet.Contains(coord),
                    IsStartEnd = coord == startCoord
                };

                var go = Instantiate(
                    isPath ? _pathTilePrefab : _turretTilePrefab,
                    _grid.AxialToWorld(coord),
                    Quaternion.identity,
                    transform);
                go.name        = $"Tile({q},{ri})";
                tile.TileObject = go;
                _grid.AddTile(tile);
            }
        }

        // rings=5, waypointRing=4 기준 정상 수치: total=91, path=43, turret=48
        Debug.Log($"Board [rings={_rings} waypointRing={_waypointRing}]: " +
                  $"total={GetTotalTileCount()}  path={GetPathTileCount()}  turret={GetTurretTileCount()}");
    }

    // ── Public API (HexGrid · IHexPathLayout에 위임) ──────────────────────────

    /// <summary>Axial 좌표로 타일을 반환합니다. 없으면 null.</summary>
    public HexTile GetTile(Vector2Int coord) => _grid.GetTile(coord);

    /// <summary>지정 좌표에 인접한 타일을 최대 6개 반환합니다.</summary>
    public List<HexTile> GetNeighbors(Vector2Int coord) => _grid.GetNeighbors(coord);

    /// <summary>center에서 헥스 거리 range 이하인 모든 타일을 반환합니다.</summary>
    public List<HexTile> GetTilesInRange(Vector2Int center, int range) =>
        _grid.GetTilesInRange(center, range);

    /// <summary>Axial 좌표를 Unity 월드 좌표로 변환합니다.</summary>
    public Vector3 AxialToWorld(Vector2Int coord) => _grid.AxialToWorld(coord);

    /// <summary>Unity 월드 좌표를 가장 가까운 Axial 좌표로 변환합니다.</summary>
    public Vector2Int WorldToAxial(Vector3 world) => _grid.WorldToAxial(world);

    /// <summary>두 Axial 좌표 사이의 최단 헥스 거리를 반환합니다.</summary>
    public int HexDistance(Vector2Int a, Vector2Int b) => _grid.HexDistance(a, b);

    /// <summary>
    /// 적이 이동할 순서대로 정렬된 월드 좌표 목록을 반환합니다.
    /// Enemy AI 스크립트에서 이 목록을 받아 순서대로 이동하면 됩니다.
    /// </summary>
    public List<Vector3> BuildWorldPath() => _pathLayout.BuildWorldPath(_grid);

    /// <summary>전체 타일 수를 반환합니다. rings=5 기준 91.</summary>
    public int GetTotalTileCount()
    {
        int n = 0;
        foreach (var _ in _grid.AllTiles) n++;
        return n;
    }

    /// <summary>경로 타일 수를 반환합니다. rings=5, waypointRing=4 기준 43.</summary>
    public int GetPathTileCount()
    {
        int n = 0;
        foreach (var t in _grid.AllTiles)
            if (t.Type == TileType.Path) n++;
        return n;
    }

    /// <summary>포탑 설치 가능 타일 수를 반환합니다. rings=5, waypointRing=4 기준 48.</summary>
    public int GetTurretTileCount()
    {
        int n = 0;
        foreach (var t in _grid.AllTiles)
            if (t.Type == TileType.Turret) n++;
        return n;
    }
}
