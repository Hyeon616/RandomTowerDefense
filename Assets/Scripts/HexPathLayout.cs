using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 헥스 맵 위의 경로 설계를 담당하는 인터페이스입니다.
///
/// 이 인터페이스를 구현하면 Board를 전혀 수정하지 않고 경로 형태를 교체할 수 있습니다.
///
/// 사용 예:
///   Board에 DefaultHexPathLayout 대신 새 구현체를 주입하면
///   완전히 다른 모양의 경로를 가진 맵으로 바뀝니다.
/// </summary>
public interface IHexPathLayout
{
    /// <summary>
    /// 경로에 포함된 모든 Axial 좌표를 집합으로 반환합니다.
    /// Board는 이 결과로 각 타일이 경로인지 포탑 자리인지 분류합니다.
    /// </summary>
    HashSet<Vector2Int> BuildPathSet(HexGrid grid);

    /// <summary>
    /// 적이 이동할 순서대로 정렬된 월드 좌표 목록을 반환합니다.
    /// Enemy AI가 이 목록을 받아 순서대로 이동하면 됩니다.
    /// </summary>
    List<Vector3> BuildWorldPath(HexGrid grid);

    /// <summary>웨이포인트 좌표 목록을 반환합니다(V0~V5, C 순).</summary>
    IReadOnlyList<Vector2Int> GetWaypointCoords();

    /// <summary>
    /// 시작이자 끝 지점(V0)의 좌표를 반환합니다.
    /// Board가 해당 타일에 IsStartEnd 플래그를 설정할 때 씁니다.
    /// </summary>
    Vector2Int GetStartCoord();
}

/// <summary>
/// 기본 경로 레이아웃입니다.
/// V0→V1→C→V5→V0→C→V4→V5→C→V3→V4→C→V2→V3→C→V1→V2→C→V0 순서의 나선형 경로를 만듭니다.
///
/// 다른 경로가 필요하면 IHexPathLayout을 새로 구현하고 Board에 주입하세요.
/// </summary>
public class DefaultHexPathLayout : IHexPathLayout
{
    private readonly int _waypointRing;

    // GetWaypointCoords()가 반환하는 배열의 인덱스에 이름을 붙입니다.
    // const는 C#에서 암묵적으로 static이므로 별도 static 키워드 없이 쓸 수 있습니다.
    private const int WpV0=0, WpV1=1, WpV2=2, WpV3=3, WpV4=4, WpV5=5, WpC=6;

    // 경로 순서를 웨이포인트 이름으로 직접 표현합니다.
    // 이 배열만 수정하면 경로 구조 전체가 바뀝니다.
    private static readonly int[] PathSequence =
    {
        WpV0, WpV1, WpC, WpV5, WpV0, WpC,
        WpV4, WpV5, WpC, WpV3, WpV4, WpC,
        WpV2, WpV3, WpC, WpV1, WpV2, WpC, WpV0
    };

    /// <param name="waypointRing">웨이포인트 V0~V5가 놓일 링 번호입니다.</param>
    public DefaultHexPathLayout(int waypointRing)
    {
        _waypointRing = waypointRing;
    }

    /// <summary>
    /// 웨이포인트 7개의 Axial 좌표를 반환합니다.
    /// 인덱스: 0=V0, 1=V1, 2=V2, 3=V3, 4=V4, 5=V5, 6=C(중심)
    /// waypointRing 값이 바뀌면 이 메서드가 연동되어 경로 전체가 자동으로 조정됩니다.
    /// </summary>
    public IReadOnlyList<Vector2Int> GetWaypointCoords()
    {
        int r = _waypointRing;
        return new[]
        {
            new Vector2Int(0,  -r),   // V0: 시작이자 끝 지점
            new Vector2Int(r,  -r),   // V1
            new Vector2Int(r,   0),   // V2
            new Vector2Int(0,   r),   // V3
            new Vector2Int(-r,  r),   // V4
            new Vector2Int(-r,  0),   // V5
            Vector2Int.zero           // C: 맵 중심
        };
    }

    /// <summary>시작이자 끝 지점인 V0의 좌표를 반환합니다.</summary>
    public Vector2Int GetStartCoord() => GetWaypointCoords()[WpV0];

    /// <summary>
    /// PathSequence 순서대로 세그먼트를 이어붙여 경로 좌표 집합을 만듭니다.
    /// HashSet을 쓰기 때문에 경로가 같은 타일을 여러 번 지나도 중복 없이 저장됩니다.
    /// </summary>
    public HashSet<Vector2Int> BuildPathSet(HexGrid grid)
    {
        var pathSet = new HashSet<Vector2Int>();
        var wps     = GetWaypointCoords();
        for (int i = 0; i < PathSequence.Length - 1; i++)
            foreach (var coord in grid.GetLine(wps[PathSequence[i]], wps[PathSequence[i + 1]]))
                pathSet.Add(coord);
        return pathSet;
    }

    /// <summary>
    /// PathSequence 순서대로 월드 좌표 목록을 만듭니다.
    /// 세그먼트 경계에서 같은 좌표가 연달아 추가되지 않도록 연속 중복을 제거합니다.
    /// </summary>
    public List<Vector3> BuildWorldPath(HexGrid grid)
    {
        var wps    = GetWaypointCoords();
        var result = new List<Vector3>();
        for (int i = 0; i < PathSequence.Length - 1; i++)
        {
            foreach (var coord in grid.GetLine(wps[PathSequence[i]], wps[PathSequence[i + 1]]))
            {
                var pos = grid.AxialToWorld(coord);
                if (result.Count == 0 || result[result.Count - 1] != pos)
                    result.Add(pos);
            }
        }
        return result;
    }
}
