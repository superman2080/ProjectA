using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 탐색에서 걸어 다닐 수 있는 영역 하나(docs/ExploreTutorial). 이 오브젝트의 <see cref="BoxCollider"/>(트리거) 박스가 곧 영역이고,
/// 씬에 하나라도 있으면 <see cref="PlayerExploreMover"/>는 그 박스들의 합 안에서만 움직인다(벽 · 카운터에 막힌다).
/// 씬에 하나도 없으면 아무것도 막지 않는다 — 지금까지의 탐색 씬은 그대로다.
///
/// <para>물리를 쓰지 않는다(이동은 여전히 위치 대입, CLAUDE.md 공통 규칙) — 막히면 축 하나씩 미끄러진다.</para>
/// </summary>
// ponytail: 박스 합만 안다(회전 무시, XZ만). 경사 · 계단 · 둥근 벽이 필요해지면 CharacterController로 올린다.
[RequireComponent(typeof(BoxCollider))]
public class ExploreWalkArea : MonoBehaviour
{
    private static readonly List<Bounds> Areas = new();
    private Bounds bounds;

    void OnEnable()
    {
        var box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        bounds = box.bounds;
        Areas.Add(bounds);
    }

    void OnDisable() => Areas.Remove(bounds);

    /// <summary>지금 자리에서 <paramref name="delta"/>만큼 가려 할 때 실제로 갈 자리. 막히면 X · Z 하나씩 미끄러진다.</summary>
    public static Vector3 Constrain(Vector3 from, Vector3 delta)
    {
        Vector3 to = from + delta;
        if (Areas.Count == 0 || Inside(to)) return to;

        Vector3 slideX = from + new Vector3(delta.x, 0f, 0f);
        if (Inside(slideX)) return slideX;
        Vector3 slideZ = from + new Vector3(0f, 0f, delta.z);
        if (Inside(slideZ)) return slideZ;
        return from;
    }

    private static bool Inside(Vector3 p)
    {
        foreach (Bounds b in Areas)
            if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) return true;
        return false;
    }
}
