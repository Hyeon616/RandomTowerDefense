using UnityEngine;

/// <summary>
/// 타일 종류.
/// Path  : 적이 지나가는 경로 타일 (웨이포인트·시작/끝 포함).
/// Turret: 포탑을 설치할 수 있는 타일.
/// </summary>
public enum TileType { Path, Turret }

/// <summary>
/// 헥스 그리드의 타일 1칸이 가지는 데이터 묶음.
/// MonoBehaviour가 아닌 순수 C# 클래스로 구성해
/// Board의 Dictionary에서 경량 관리한다.
/// </summary>
public class HexTile
{
    /// <summary>Axial 좌표 (q, r). s = -q-r 이므로 별도 저장 안 함.</summary>
    public Vector2Int Coord;

    /// <summary>경로 타일인지 포탑 타일인지 구분.</summary>
    public TileType Type;

    /// <summary>
    /// 웨이포인트(V0~V5, C) 여부.
    /// 경로 세그먼트의 끝점이자 적 AI가 방향을 바꾸는 지점이다.
    /// </summary>
    public bool IsWaypoint;

    /// <summary>
    /// 시작 겸 끝 타일(V0) 여부.
    /// 적이 스폰되고 최종적으로 돌아와야 하는 지점이다.
    /// </summary>
    public bool IsStartEnd;

    /// <summary>씬에 생성된 실제 GameObject. Destroy 시 참조 정리용.</summary>
    public GameObject TileObject;
}
