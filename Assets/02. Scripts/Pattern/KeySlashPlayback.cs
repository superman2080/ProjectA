using UnityEngine;

namespace PatternSpace
{
    /// <summary>
    /// 키 베기 한 번의 재생 구간과 배속(docs/KeySlashTool D19~D21). <b>플레이어(<c>CharacterActionPlayer</c>)와
    /// 적 반응(<c>EnemyDirector</c>)이 같은 함수를 부른다</b> — 각자 계산하면 두 임팩트가 언젠가 어긋난다.
    ///
    /// <para><b>배속은 박과 다음 노트가 정한다.</b> 재생 구간이 창 = min(박 길이, 다음 노트까지) 안에 끝나도록 올리고,
    /// 저작 배속보다 내려가지 않는다. <b>상한이 없다</b> — 창이 0에 가까울 때만 <c>minWindow</c>(한 프레임)로 막는다.</para>
    ///
    /// <para><b>일반 노드는 저작한 Start부터 End까지 재생한다</b>(docs/KeySlashStartPlayback D1) — 임팩트 앞의 준비 동작이 보이고,
    /// 칼은 입력보다 <c>(Impact − Start) / 배속</c> 뒤에 닿는다. 트림 전체가 창 안에 들어가므로 임팩트도 다음 노트 전에 온다.</para>
    ///
    /// <para>마지막 노드는 임팩트가 <c>Deadline + ImpactOffset</c>(절단 순간)에 오도록 시작 지점을 그 배속으로 역산한다.
    /// 역산한 시작점이 트림 앞이면 배속을 내려서라도 정렬을 지킨다 — 이때만 저작 배속이 하한이 아니다.</para>
    /// </summary>
    public static class KeySlashPlayback
    {
        /// <summary>박 수를 지정하지 않은 변주(<c>beats</c> 0)가 쓰는 길이.</summary>
        public const float DefaultBeats = 1f;

        public readonly struct Play
        {
            /// <summary>재생 시작·끝(클립 절대 초).</summary>
            public readonly float From, End;

            /// <summary>재생 배속.</summary>
            public readonly float Speed;

            /// <summary>칼이 닿는 순간(절대, <c>Time.time</c> 축).</summary>
            public readonly float ImpactAt;

            /// <summary>저작 배속 대비 배수(적 클립이 같은 배수로 빨라진다, D21).</summary>
            public readonly float Multiplier;

            public Play(float from, float end, float speed, float impactAt, float multiplier)
            {
                From = from;
                End = end;
                Speed = speed;
                ImpactAt = impactAt;
                Multiplier = multiplier;
            }

            public bool IsEmpty => End - From <= 0f;
        }

        /// <param name="minWindow">창 하한(보통 한 프레임). 0으로 나누기 방지일 뿐 배속 상한이 아니다.</param>
        public static Play Resolve(ClipAlignment a, in KeySlashInfo info, float now, float minWindow)
        {
            float trimStart = a.StartOffset;
            float end = trimStart + a.ResolvedDuration;
            float impact = a.ImpactTime > 0f ? a.ImpactTime : trimStart;
            float baseSpeed = a.Speed;
            float window = Window(a, info, now, minWindow);

            float from, speed;

            bool anchored = info.IsLastNode && (info.Lands || info.Kind == KeySlashKind.Scheduled) && info.Template != null && !float.IsNaN(info.Deadline);
            if (anchored)
            {
                float toImpact = Mathf.Max(info.Deadline + info.Template.ImpactOffset - now, 0f);

                // 임팩트 이후 꼬리가 '다음 노트 − 임팩트' 안에 끝나는 배속. 임팩트가 창 밖이면 맞출 수 없어 저작 배속.
                speed = baseSpeed;
                if (!float.IsPositiveInfinity(window) && window > toImpact + 0.0001f)
                    speed = Mathf.Max(baseSpeed, (end - impact) / (window - toImpact));

                // 시작점이 트림 앞으로 넘어가면 배속을 내려 트림 시작에서 출발한다 — 임팩트가 절단 순간에 오는 것이
                // '다음 노트 전에 끝남'보다 이긴다(QA BUG-2). 그만큼 꼬리가 남으면 다음 입력이 끊는다.
                from = impact - toImpact * speed;
                if (from < trimStart)
                {
                    from = trimStart;
                    if (toImpact > 0.0001f && impact > trimStart) speed = (impact - trimStart) / toImpact;
                }
            }
            else
            {
                from = trimStart;
                speed = float.IsPositiveInfinity(window) ? baseSpeed : Mathf.Max(baseSpeed, (end - from) / window);
            }

            speed = Mathf.Max(speed, 0.01f);
            float impactAt = now + Mathf.Max(impact - from, 0f) / speed;
            return new Play(from, end, speed, impactAt, speed / baseSpeed);
        }

        /// <summary>
        /// 적 클립을 같은 순간에 맞춘다 — 적 임팩트가 플레이어 <see cref="Play.ImpactAt"/>에 오고, 배속은 같은 배수(D8·D21).
        /// <paramref name="skipClip"/>은 트림 시작에서 건너뛸 클립 초, <paramref name="delay"/>는 지금부터 몇 초 뒤에 시작할지다.
        /// 적 Impact까지가 칼이 닿기까지보다 길면 앞을 건너뛰고(delay 0), 짧으면 시작을 늦춘다(skip 0) —
        /// 맞는 클립은 Start→Impact가 짧아 즉시 틀면 칼보다 먼저 젖혀진다(docs/KeySlashStartPlayback D3).
        /// </summary>
        public static void ResolveEnemy(ClipAlignment enemy, in Play player, float now, out float speed, out float skipClip, out float delay)
        {
            speed = Mathf.Max(enemy.Speed * player.Multiplier, 0.01f);

            float trimStart = enemy.StartOffset;
            float impact = enemy.ImpactTime > 0f ? enemy.ImpactTime : trimStart;
            float toImpact = Mathf.Max(player.ImpactAt - now, 0f);
            float lead = (impact - trimStart) / speed;   // 적 클립 시작 → 적 임팩트(실시간)

            delay = Mathf.Max(toImpact - lead, 0f);
            skipClip = Mathf.Max(impact - toImpact * speed, trimStart) - trimStart;
        }

        private static float Window(ClipAlignment a, in KeySlashInfo info, float now, float minWindow)
        {
            float window = float.PositiveInfinity;

            if (info.Bpm > 0f)
                window = (a.Beats > 0f ? a.Beats : DefaultBeats) * 60f / info.Bpm;

            if (!float.IsNaN(info.NextNoteTime))
                window = Mathf.Min(window, info.NextNoteTime - now);

            return float.IsPositiveInfinity(window) ? window : Mathf.Max(window, minWindow);
        }
    }
}
