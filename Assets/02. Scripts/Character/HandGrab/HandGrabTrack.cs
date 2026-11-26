using System;
using System.ComponentModel;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>손 집기 마커를 올리는 트랙(docs/HandGrab). 바인딩 = 대역의 <see cref="HandGrabRig"/>.</summary>
[TrackBindingType(typeof(HandGrabRig))]
[TrackColor(0.35f, 0.75f, 0.55f)]
public class HandGrabTrack : MarkerTrack { }

public enum HandGrabAction { Reach, Grab, MoveTo, Release, LookAt, LookAway }

/// <summary>
/// 손 집기 사건 하나(docs/HandGrab). Signal과 달리 대상 · 손 · 시간을 필드로 든다 —
/// 대상은 <c>ExposedReference</c>라 씬 오브젝트를 가리키고, 받는 쪽(<see cref="HandGrabRig"/>)이 그래프의 resolver로 푼다.
///
/// <para>⚠ 지나갈 때만 발동한다 — 에디터 스크럽(커서 끌기)으로 손 상태를 되감지 않는다(재생 중에만 정확).</para>
/// </summary>
[Serializable, DisplayName("Hand Grab")]
public class HandGrabMarker : Marker, INotification
{
    public HandGrabAction action;
    public HandSide hand;

    [Tooltip("Reach: GrabPoint가 붙은 오브젝트 · MoveTo/Release(PutDown): 집은 GrabPoint가 올 자세 · LookAt: 볼 대상.")]
    public ExposedReference<Transform> target;

    [Tooltip("Reach · MoveTo · PutDown에 걸리는 시간(초).")]
    [Min(0.01f)] public float duration = 0.5f;

    [Tooltip("Reach · MoveTo 동안 허리 숙임(0 = 똑바로, 1 = 다 숙임).")]
    [Range(0f, 1f)] public float lean = 1f;

    [Tooltip("Release: 놓는 법.")]
    public HandRelease release = HandRelease.Keep;

    public PropertyName id => new PropertyName(nameof(HandGrabMarker));
}
