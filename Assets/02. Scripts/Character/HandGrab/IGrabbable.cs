using System;
using UnityEngine;

public enum HandSide { Left, Right }

/// <summary>손가락 접촉점이 없는 손가락을 굽히는 각도표(<see cref="HandGrabRig"/>).</summary>
public enum GripPose { Grip, Pinch, Flat }

/// <summary>
/// 손 하나가 물체에 닿는 자리(docs/HandGrab) — 손바닥 자리 하나 + 손가락 다섯의 끝마디 자리.
/// <para>⚠ 자세는 모델과 무관한 규약: <see cref="palm"/>의 <c>forward</c> = 손가락 방향, <c>up</c> = 손등.
/// 손가락 자리는 <b>끝마디 관절</b>(손톱 뿌리 쯤)이 올 곳이다 — 손가락 IK(Two Bone, 첫마디 → 끝마디)가 그 관절을 거기로 보낸다.</para>
/// </summary>
[Serializable]
public class HandContact
{
    [Tooltip("손바닥 가운데가 올 자리(forward = 손가락, up = 손등).")]
    public Transform palm;

    [Tooltip("끝마디 관절이 닿을 자리 — 0 엄지 · 1 검지 · 2 중지 · 3 약지 · 4 소지. 비운 손가락은 쥐기 포즈 각도로 굽힌다.")]
    public Transform[] fingers = new Transform[5];

    public Transform Finger(int i) => fingers != null && i < fingers.Length ? fingers[i] : null;
}

/// <summary>
/// 컷신 대역이 손으로 쥘 수 있는 물체(docs/HandGrab). <see cref="HandGrabRig"/>는 이 인터페이스만 안다 —
/// 기본 구현은 <see cref="GrabPoint"/>, 쥐었을 때 특별한 반응이 필요한 물체는 직접 구현한다.
/// </summary>
public interface IGrabbable
{
    /// <summary><c>MoveTo</c> · <c>PutDown</c>의 기준 자세 — 목적지 Transform은 이 Transform이 올 자세다.</summary>
    Transform Reference { get; }

    /// <summary>쥔 손 뼈 밑으로 옮겨 붙일 루트.</summary>
    Transform AttachRoot { get; }

    /// <summary>접촉점이 없는 손가락의 굽힘 각도표와 세기.</summary>
    GripPose Grip { get; }
    float GripAmount { get; }

    /// <summary>그 손이 닿는 자리. 없으면(그 손으로 못 쥔다) false.</summary>
    bool TryGetContact(HandSide side, out HandContact contact);

    /// <summary>처음 쥐는 순간(원래 부모 기억 등).</summary>
    void OnGrabbed();

    /// <summary>원래 부모 밑으로 돌려놓는다(월드 자세 유지).</summary>
    void PutBack();

    /// <summary>손에서 놓여 떨어진다. <paramref name="floorY"/> = 대역 발 높이(하한).</summary>
    void Drop(Vector3 velocity, float floorY);
}
