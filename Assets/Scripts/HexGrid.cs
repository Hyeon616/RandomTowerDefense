using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 헥스 그리드의 좌표 수학과 타일 데이터 저장을 전담하는 순수 C# 클래스입니다.
/// MonoBehaviour에 의존하지 않아 단독으로 테스트하거나 다른 시스템에서 재사용할 수 있습니다.
///
/// 좌표계: Pointy-top Axial (q, r)
///   - 월드 변환: x = size×√3×(q + r×0.5),  z = size×1.5×r
///   - 거리: max(|Δq|, |Δr|, |Δq+Δr|)
/// </summary>
public class HexGrid
{
    // 헥스 외접원 반지름. 이 값이 결정되면 모든 좌표 변환이 자동으로 이 크기를 기준으로 동작합니다.
    private readonly float _size;

    // Axial 좌표 → HexTile. O(1) 조회를 위해 Dictionary를 씁니다.
    private readonly Dictionary<Vector2Int, HexTile> _tiles = new();

    // Pointy-top 헥스의 6방향 이웃 오프셋(동·북동·북서·서·남서·남동 순).
    // 인스턴스마다 동일한 값이므로 static readonly로 메모리를 한 번만 씁니다.
    private static readonly Vector2Int[] Directions =
    {
        new(1, 0), new(1, -1), new(0, -1),
        new(-1, 0), new(-1, 1), new(0, 1)
    };

    public float Size => _size;

    // Board가 타일 수 집계 등에 쓸 수 있도록 읽기 전용으로 노출합니다.
    public IEnumerable<HexTile> AllTiles => _tiles.Values;

    public HexGrid(float size)
    {
        _size = size;
    }

    // ── 타일 관리 ─────────────────────────────────────────────────────────────

    /// <summary>타일을 그리드에 등록합니다. 같은 좌표가 이미 있으면 덮어씁니다.</summary>
    public void AddTile(HexTile tile) => _tiles[tile.Coord] = tile;

    /// <summary>등록된 타일을 모두 제거합니다. 관련 GameObject 정리는 호출 측에서 해야 합니다.</summary>
    public void Clear() => _tiles.Clear();

    // ── 타일 조회 ─────────────────────────────────────────────────────────────

    /// <summary>Axial 좌표로 타일을 반환합니다. 없으면 null.</summary>
    public HexTile GetTile(Vector2Int coord) =>
        _tiles.TryGetValue(coord, out var tile) ? tile : null;

    /// <summary>
    /// 지정 좌표에 인접한 타일을 최대 6개 반환합니다.
    /// 그리드 경계 밖 방향은 자동으로 제외됩니다.
    /// </summary>
    public List<HexTile> GetNeighbors(Vector2Int coord)
    {
        var result = new List<HexTile>(6);
        foreach (var dir in Directions)
            if (_tiles.TryGetValue(coord + dir, out var t))
                result.Add(t);
        return result;
    }

    /// <summary>
    /// center에서 헥스 거리 range 이하인 모든 타일을 반환합니다.
    /// 포탑 사거리 안의 타일을 구할 때 사용합니다.
    /// </summary>
    public List<HexTile> GetTilesInRange(Vector2Int center, int range)
    {
        var result = new List<HexTile>();
        for (int q = -range; q <= range; q++)
        {
            // r 범위를 clamp하지 않으면 마름모 모양이 되므로 육각형이 되도록 잘라냅니다.
            int rMin = Mathf.Max(-range, -q - range);
            int rMax = Mathf.Min(range,  -q + range);
            for (int r = rMin; r <= rMax; r++)
                if (_tiles.TryGetValue(new Vector2Int(center.x + q, center.y + r), out var tile))
                    result.Add(tile);
        }
        return result;
    }

    // ── 좌표 변환 ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Axial 좌표(q, r)를 Unity 월드 좌표(x, 0, z)로 변환합니다.
    /// 타일 배치 위치나 적의 이동 목표를 계산할 때 사용합니다.
    /// </summary>
    public Vector3 AxialToWorld(Vector2Int coord)
    {
        float x = _size * Mathf.Sqrt(3f) * (coord.x + coord.y * 0.5f);
        float z = _size * 1.5f * coord.y;
        return new Vector3(x, 0f, z);
    }

    /// <summary>
    /// Unity 월드 좌표를 가장 가까운 Axial 좌표로 변환합니다.
    /// 마우스 클릭 위치로 어떤 타일인지 알아낼 때 사용합니다.
    /// </summary>
    public Vector2Int WorldToAxial(Vector3 world)
    {
        float q = (Mathf.Sqrt(3f) / 3f * world.x - 1f / 3f * world.z) / _size;
        float r = 2f / 3f * world.z / _size;
        return HexRound(q, r);
    }

    /// <summary>
    /// 두 Axial 좌표 사이의 최단 헥스 거리를 반환합니다.
    /// 인접 타일은 항상 1, 두 칸 거리는 2입니다.
    /// </summary>
    public int HexDistance(Vector2Int a, Vector2Int b)
    {
        int dq = a.x - b.x;
        int dr = a.y - b.y;
        return Mathf.Max(Mathf.Abs(dq), Mathf.Abs(dr), Mathf.Abs(dq + dr));
    }

    /// <summary>
    /// 두 헥스 좌표를 잇는 직선 위의 모든 좌표를 순서대로 반환합니다.
    /// 경로 세그먼트를 만들 때 HexPathLayout이 이 메서드를 사용합니다.
    /// </summary>
    public List<Vector2Int> GetLine(Vector2Int from, Vector2Int to)
    {
        int n      = HexDistance(from, to);
        var result = new List<Vector2Int>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            float t = n == 0 ? 0f : (float)i / n;
            result.Add(HexRound(Mathf.Lerp(from.x, to.x, t), Mathf.Lerp(from.y, to.y, t)));
        }
        return result;
    }

    // 소수점 헥스 좌표를 가장 가까운 정수 헥스로 snap합니다.
    // 헥스는 q+r+s=0 규칙을 지켜야 하므로, 반올림 오차가 가장 큰 축을 나머지 두 축으로 재계산합니다.
    private Vector2Int HexRound(float q, float r)
    {
        float s  = -q - r;
        int   qi = Mathf.RoundToInt(q);
        int   ri = Mathf.RoundToInt(r);
        int   si = Mathf.RoundToInt(s);

        float dq = Mathf.Abs(qi - q);
        float dr = Mathf.Abs(ri - r);
        float ds = Mathf.Abs(si - s);

        if      (dq > dr && dq > ds) qi = -ri - si;
        else if (dr > ds)             ri = -qi - si;

        return new Vector2Int(qi, ri);
    }
}
