using System;
using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 클립 하나를 <b>임팩트 프레임 기준으로 정렬</b>하는 데 필요한 값 묶음.
    ///
    /// <para>플레이어(<see cref="CharacterActionPlayer"/>)와 적(<c>EnemyView</c>)이 <b>같은 정렬 규칙</b>을 쓰게 하는 것이
    /// 이 타입의 존재 이유다. 칼이 지나가는 순간을 양쪽이 같은 식으로 계산해야
    /// "적 칼이 지나가는 순간 = 플레이어 칼이 지나가는 순간"이 구조적으로 성립한다.</para>
    ///
    /// <para><b>공유하는 것은 임팩트 순간 하나뿐이다.</b> 두 클립은 길이도, 저작 배속도, 압축을 유발하는 제약도
    /// 다르므로(플레이어는 다음 패턴까지의 여유, 적은 처치 확정~임팩트 간격) 배속이 같아질 이유가 없다.
    /// 그래서 <b>시작이나 끝을 맞추는 정렬은 원리적으로 성립하지 않는다</b> — 시작을 맞춰도 배속이 다르면
    /// 임팩트가 어긋난다. 각 배우는 같은 절대 시각에 자기 임팩트 프레임이 오도록
    /// <b>자기 시작 시점(<see cref="ResolveScheduleStart"/>)과 자기 배속(<see cref="ResolvePlaySpeed"/>)을 역산</b>한다.
    /// 그래서 이 두 메서드가 전부 <c>impactAlignTime</c>을 받는다.</para>
    ///
    /// <para>⚠ <b>배속은 클립 전체에 걸린다</b>(Animator의 Speed Multiplier). <see cref="ResolvePlaySpeed"/>는
    /// <i>임팩트 이전</i> 구간만 보고 배속을 정하지만 그 값이 임팩트 이후에도 적용되므로,
    /// <see cref="ImpactTime"/>을 뒤에 찍을수록 마무리 동작까지 빨라진다.</para>
    ///
    /// <para>오서링은 <c>Tools/Pattern Action Editor</c>(Start/Impact/End)로 한다.</para>
    /// </summary>
    [Serializable]
    public class ClipAlignment
    {
        [Tooltip("재생할 클립. 비우면 무연출.")]
        [SerializeField] private AnimationClip clip;

        [Tooltip("트림 시작 오프셋(초). 선딜레이 제거용.")]
        [SerializeField] private float startOffset = 0f;

        [Tooltip("트림 길이(초). 0 이하면 클립 끝까지.")]
        [SerializeField] private float duration = 0f;

        [Tooltip("칼날이 표적/상대를 지나가는 프레임의 클립 절대 시각(초). 0 이하거나 트림 범위 밖이면 트림 끝으로 폴백.")]
        [SerializeField] private float impactTime = 0f;

        [Tooltip("기본 배속(하한). 입력 구간이 짧으면 소비자가 자동으로 더 배속한다.")]
        [SerializeField] private float speed = 1f;

        [Tooltip("마지막 베기 '이전'의 칼질 프레임들(클립 절대 초). ImpactTime과 같은 좌표다.\n" +
                 "ImpactTime은 언제나 마지막 베기에 찍는다 — 표적이 갈라지는 시각이 거기 정렬되기 때문.\n" +
                 "여기 값들은 타격감(다중 히트스톱) 전용이며 절단·판정을 움직이지 않는다.")]
        [SerializeField] private float[] extraImpactTimes;

        [Tooltip("재생 길이를 박 수로 지정한다(합·밀림·견제 클립 전용). 0이면 박 지정 없음 = 저작 배속 그대로.\n" +
                 "박 → 초 변환은 곡의 BPM으로 런타임에 하고, 배속은 1 미만으로 내려가지 않는다(BeatClip).\n" +
                 "⚠ 임팩트 정렬 슬롯(PlayerAttack 등)은 이 값을 무시한다 — 그쪽 배속은 임팩트가 정한다.")]
        [Min(0f)]
        [SerializeField] private float beats;

        [Tooltip("이 슬롯이 연결된 Beat Clip Library 원소의 id. 비면 손 저작 슬롯이다.\n" +
                 "에디터 동기화 전용 — 런타임은 읽지 않는다.")]
        [SerializeField] private string libraryEntryId;

        public AnimationClip Clip => clip;

        /// <summary>지정 박 수. 0이면 박 지정 없음(저작 배속 그대로).</summary>
        public float Beats => Mathf.Max(beats, 0f);

        /// <summary>연결된 라이브러리 원소 id. 비면(null/빈 문자열) 손 저작 슬롯이다. 에디터 전용 의미다.</summary>
        public string LibraryEntryId => libraryEntryId;

        /// <summary>트림 길이(클립 초) — 저작 툴이 라이브러리 값과 대조하는 데 쓴다.</summary>
        public float Duration => duration;

        /// <summary>저작 배속 원값(하한 보정 전) — 저작 툴이 라이브러리 값과 대조하는 데 쓴다.</summary>
        public float RawSpeed => speed;
        public float StartOffset => startOffset;
        public float ImpactTime => impactTime;
        public float Speed => Mathf.Max(speed, 0.01f);

        /// <summary>
        /// 마지막 베기 이전의 칼질들. <b>트림 시작 기준 상대 초</b>로 변환해 오름차순으로 돌려준다.
        ///
        /// <para>버리는 것 둘 — 트림 구간 밖, 그리고 <see cref="ResolvedImpactSpan"/> <b>이상</b>인 값.
        /// 뒤쪽을 버리는 이유는 저작 모델이 "임팩트 이전"이기 때문이다. 남겨 두면 정지가 절단 뒤에 와서
        /// <b>몸이 갈라진 뒤에 화면이 멈춘다</b>.</para>
        ///
        /// <para>호출마다 배열을 만든다 — 재생 시작에 한 번만 부르는 경로다(매 프레임 아님).</para>
        /// </summary>
        public float[] ResolvedExtraImpactSpans
        {
            get
            {
                if (extraImpactTimes == null || extraImpactTimes.Length == 0) return System.Array.Empty<float>();

                float impactSpan = ResolvedImpactSpan;
                var list = new System.Collections.Generic.List<float>(extraImpactTimes.Length);

                for (int i = 0; i < extraImpactTimes.Length; i++)
                {
                    float span = extraImpactTimes[i] - startOffset;
                    if (span <= 0f || span >= impactSpan) continue;
                    list.Add(span);
                }

                list.Sort();
                return list.ToArray();
            }
        }

        /// <summary>
        /// 이 클립이 재생 중 소비할 <b>총 정지 시간</b>(초). 재생을 그만큼 일찍 시작하는 '예산'의 유일한 출처다.
        /// <paramref name="perStop"/>이 0이면(히트스톱 꺼짐) 0 — 예산과 실제 정지가 자동으로 일치한다.
        /// </summary>
        public float TotalFreeze(float perStop)
        {
            if (perStop <= 0f) return 0f;
            return ResolvedExtraImpactSpans.Length * perStop;
        }

        /// <summary>배선된 클립이 있고 트림 길이가 양수인지. 아니면 무연출로 넘긴다.</summary>
        public bool IsUsable => clip != null && ResolvedDuration > 0f;

        /// <summary>트림 길이(초). <see cref="duration"/>이 0 이하면 클립 끝까지로 본다. 클립이 없으면 0.</summary>
        public float ResolvedDuration
        {
            get
            {
                if (duration > 0f) return duration;
                if (clip == null) return 0f;
                return Mathf.Max(clip.length - startOffset, 0f);
            }
        }

        /// <summary>
        /// 트림 시작부터 임팩트 프레임까지의 길이(클립 초). 배속 역산의 기준이다.
        /// 임팩트가 오서링되지 않았거나(0 이하) 트림 범위 밖이면 <b>트림 끝</b>으로 폴백한다 —
        /// 그래야 값이 없는 기존 데이터도 그대로 동작한다.
        /// </summary>
        public float ResolvedImpactSpan
        {
            get
            {
                float dur = ResolvedDuration;
                if (impactTime <= 0f) return dur;

                float span = impactTime - startOffset;
                if (span <= 0f || span > dur) return dur;

                return span;
            }
        }

        /// <summary>
        /// 임팩트 프레임이 <paramref name="impactAlignTime"/>에 오도록 <b>재생을 시작해야 하는 시각</b>.
        /// <paramref name="earliest"/>보다 이르면 그 값으로 잘린다(첫 노드보다 먼저 휘두를 수 없다).
        /// </summary>
        public float ResolveScheduleStart(float impactAlignTime, float earliest)
        {
            return Mathf.Max(impactAlignTime - ResolvedImpactSpan / Speed, earliest);
        }

        /// <summary>
        /// 지금(<paramref name="now"/>) 재생을 시작할 때 임팩트를 <paramref name="impactAlignTime"/>에 맞추기 위한 배속.
        /// <paramref name="maxSpeed"/>로 클램프하며, <paramref name="clamped"/>가 true면 <b>정렬이 깨진 것</b>이다(경고 대상).
        /// </summary>
        public float ResolvePlaySpeed(float now, float impactAlignTime, float maxSpeed, out bool clamped)
        {
            float remaining = Mathf.Max(impactAlignTime - now, 0.0001f);
            float needed = ResolvedImpactSpan / remaining;
            float cap = Mathf.Max(maxSpeed, Speed);

            clamped = needed > cap;
            return Mathf.Clamp(needed, Speed, cap);
        }

#if UNITY_EDITOR
        /// <summary>임팩트 프레임이 트림 구간 안에 있는지 검증한다. 미지정(0 이하)은 정상 — 트림 끝으로 폴백하기 때문.</summary>
        public void ValidateImpactTime(UnityEngine.Object context, string label)
        {
            if (impactTime <= 0f) return;

            float dur = ResolvedDuration;
            if (dur <= 0f) return;

            float trimEnd = startOffset + dur;
            if (impactTime < startOffset || impactTime > trimEnd)
            {
                Debug.LogWarning(
                    $"[ClipAlignment] '{context.name}'의 {label} ImpactTime({impactTime:0.000}s)이 " +
                    $"트림 구간 [{startOffset:0.000}s, {trimEnd:0.000}s] 밖입니다. 트림 끝으로 폴백합니다.", context);
            }

            if (extraImpactTimes == null) return;

            float impactSpan = ResolvedImpactSpan;
            for (int i = 0; i < extraImpactTimes.Length; i++)
            {
                float span = extraImpactTimes[i] - startOffset;
                if (span > 0f && span < impactSpan) continue;

                Debug.LogWarning(
                    $"[ClipAlignment] '{context.name}'의 {label} 추가 임팩트[{i}]({extraImpactTimes[i]:0.000}s)가 " +
                    $"트림 시작~마지막 베기 구간 밖입니다. 무시됩니다 — 추가 스톱은 마지막 베기보다 앞이어야 합니다.", context);
            }
        }

        /// <summary>마이그레이션 전용 기입 경로(구 Pattern 필드 → playerAttack 이관). 런타임은 호출하지 않는다.</summary>
        public void EditorAssign(AnimationClip newClip, float newStartOffset, float newDuration, float newImpactTime, float newSpeed)
        {
            clip = newClip;
            startOffset = newStartOffset;
            duration = newDuration;
            impactTime = newImpactTime;
            speed = newSpeed;
        }

        /// <summary>툴 기입 경로(박 포함). 런타임은 호출하지 않는다.</summary>
        public void EditorAssign(AnimationClip newClip, float newStartOffset, float newDuration, float newImpactTime, float newSpeed, float newBeats)
        {
            EditorAssign(newClip, newStartOffset, newDuration, newImpactTime, newSpeed);
            beats = Mathf.Max(newBeats, 0f);
        }

        /// <summary>추가 칼질 마크 원본(클립 절대 초, 정렬·필터 전). 툴 표시용.</summary>
        public float[] EditorExtraImpactTimes => extraImpactTimes ?? System.Array.Empty<float>();

        /// <summary>추가 칼질 마크를 통째로 바꾼다(Key Slash Tool). 비우려면 빈 배열이나 null.</summary>
        public void EditorSetExtraImpacts(float[] times) =>
            extraImpactTimes = times != null && times.Length > 0 ? (float[])times.Clone() : null;

        /// <summary>지정 박만 바꾼다(툴의 클램프·빈 칸 채우기).</summary>
        public void EditorSetBeats(float newBeats) => beats = Mathf.Max(newBeats, 0f);

        /// <summary>
        /// 라이브러리 원소의 <b>라이브러리 소유 필드</b>(클립 · 트림 · 저작 배속)만 복사한다.
        /// 박(슬롯 소유)·임팩트 마크는 건드리지 않는다 — 동기화가 덮는 범위가 정확히 이것이다(Plan 1 D-7).
        /// </summary>
        /// <param name="includeImpact">임팩트 정렬 슬롯(결정타 등)이면 임팩트도 라이브러리 소유다.</param>
        public void EditorCopyLibraryOwned(ClipAlignment source, bool includeImpact = false)
        {
            if (source == null) return;

            clip = source.clip;
            startOffset = source.startOffset;
            duration = source.duration;
            speed = source.speed;
            if (includeImpact) impactTime = source.impactTime;
        }

        /// <summary>
        /// 라이브러리 원소를 이 슬롯에 새로 배정한다 — 라이브러리 소유 필드를 복사하고 연결 id를 기입한다.
        /// 합·밀림·견제 슬롯은 정렬 대상이 아니므로 임팩트 마크는 비운다(남기면 <c>OnValidate</c>가 경고한다).
        /// </summary>
        /// <param name="keepImpact">임팩트 정렬 슬롯이면 라이브러리의 임팩트를 가져오고 추가 칼질(슬롯 소유)은 둔다.</param>
        public void EditorLinkToLibrary(ClipAlignment source, string entryId, float newBeats, bool keepImpact = false)
        {
            EditorCopyLibraryOwned(source, keepImpact);
            if (!keepImpact)
            {
                impactTime = 0f;
                extraImpactTimes = null;
            }
            beats = Mathf.Max(newBeats, 0f);
            libraryEntryId = entryId;
        }

        /// <summary>연결 끊기 — 이후 동기화 대상에서 빠지고 손 저작 슬롯이 된다. 값은 그대로 둔다.</summary>
        public void EditorUnlinkLibrary() => libraryEntryId = null;

        /// <summary>라이브러리 소유 필드가 <paramref name="source"/>와 같은가(동기화 어긋남 검사).</summary>
        public bool EditorMatchesLibraryOwned(ClipAlignment source, bool includeImpact = false)
        {
            if (source == null) return false;

            return clip == source.clip
                && Mathf.Approximately(startOffset, source.startOffset)
                && Mathf.Approximately(duration, source.duration)
                && Mathf.Approximately(speed, source.speed)
                && (!includeImpact || Mathf.Approximately(impactTime, source.impactTime));
        }

        /// <summary>임팩트 마크가 찍혀 있는가(정렬 대상이 아닌 슬롯의 오해 검사).</summary>
        public bool HasImpactMarks => impactTime > 0f || HasExtraImpacts;

        /// <summary>추가 칼질(다중 히트스톱) 마크가 있는가.</summary>
        public bool HasExtraImpacts => extraImpactTimes != null && extraImpactTimes.Length > 0;
#endif
    }
}
