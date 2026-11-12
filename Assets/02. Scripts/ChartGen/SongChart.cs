using System;
using PatternSpace;
using UnityEngine;

namespace ChartGen
{
    [Serializable]
    public class SongChartEntry
    {
        /// <summary>이 그룹에 배정된 패턴 템플릿(모양). 원본 에셋을 그대로 참조하며 복제하지 않는다.</summary>
        public Pattern template;

        /// <summary>입력 판정 절대시각(초). 곡의 실제 비트 위치 — 고정값이며, 재저장해도 바뀌지 않는다.</summary>
        public float[] onsetTimes;

        /// <summary>곡이 소유하는 노드별 노출시간(연출용, 초). 굽는 에디터에서 편집 가능한 저작 데이터.</summary>
        public float[] exposureDurations;

        /// <summary>굽는 시점의 계산값 스냅샷(스폰 절대시각, 초). exposureDurations를 바꾸고 재저장하지 않으면 실제 값과 어긋날 수 있다.</summary>
        public float[] spawnTimes;

        /// <summary>
        /// 이 엔트리의 전투 지시(누가 휘두르는가 / 처치 여부 / 투사체). 비어 있으면 무연출 폴백이라
        /// 기존 채보가 그대로 재생된다. <c>EnemyDirector</c>가 <c>ChartPlayer</c>를 통해 받는다.
        /// </summary>
        public EnemySpace.EnemyCue enemyCue = new EnemySpace.EnemyCue();
    }

    [CreateAssetMenu(fileName = "SongChart", menuName = "Scriptable Objects/Song Chart")]
    public class SongChart : ScriptableObject
    {
        /// <summary>곡 본체. <see cref="intro"/>가 있으면 이것이 <b>반복부</b>다(StageMode.Loop에서 끝없이 반복).</summary>
        public AudioClip song;

        /// <summary>
        /// 앞에 <b>한 번만</b> 나오는 도입부(docs/IntroLoopSong). <b>비우면 예전 동작</b>(곡 = <see cref="song"/> 하나).
        /// 채보 시각은 도입부 시작이 0이고, 반복부는 도입부 끝에 샘플 단위로 이어 붙는다.
        ///
        /// <para><b>⚠ 도입부·반복부 모두 마디의 정수배여야 한다</b> — 도입부가 어긋나면 반복부 첫 박부터 전부 격자에서 밀린다.
        /// 길이가 샘플 단위로 보존되도록 PCM · Decompress On Load · Preload Audio Data를 권장한다(압축 패딩).</para>
        /// </summary>
        public AudioClip intro;

        [Range(1, 30)] public int level = 1;

        /// <summary>곡의 BPM. 자동 감지 없이 굽는 에디터에서 디자이너가 직접 입력한다.</summary>
        public float bpm = 120f;

        /// <summary>첫 박이 시작하는 절대시각(초). 굽는 에디터에서 직접 입력한다.</summary>
        public float beatOffset = 0f;

        /// <summary>
        /// 마디당 박 수. <b>런타임도 쓴다</b> — 재시도 되감기를 마디로 올림하는 선택지
        /// (<c>ChartPlayer.rewindToBar</c>)와 굽기 툴의 루프 규격 검사가 이 값을 요구한다.
        ///
        /// <para><b>⚠ <c>BeatGrid</c>는 이 값을 모른다</b>(<c>subdivisionsPerBeat</c>만 안다).
        /// 마디 계산은 툴과 런타임이 하고, 그 struct는 Unity 비의존 순수 코어라 개념을 늘리지 않는다.</para>
        /// </summary>
        [Min(1)] public int beatsPerBar = 4;

        /// <summary>
        /// 이 채보를 <b>어느 편집기로 저작했는가</b>. <b>런타임은 읽지 않는다</b> —
        /// <see cref="patternPool"/>과 같은 성격(굽기 툴 전용 저작 메타데이터)이다.
        ///
        /// <para><b>⚠ <c>StageMode</c>와 다른 물건이다.</b> 그쪽은 "어떻게 재생하는가"이고 이것은
        /// "어느 화면으로 다시 열까"다. 기본값이 <see cref="ChartAuthoring.Linear"/>여야 기존 채보가
        /// 지금 편집기로 열린다(회귀 0).</para>
        /// </summary>
        public ChartAuthoring authoredWith = ChartAuthoring.Linear;

        /// <summary>
        /// 이 곡이 쓸 패턴 목록. <b>비우면 템플릿 폴더 전체</b>를 쓴다(기존 동작).
        ///
        /// <para>곡마다 어울리는 패턴이 다르므로 <b>선택은 채보의 성질</b>이고, 그래서 엔트리와 같은 곳에 산다 —
        /// 채보를 다시 열어 재분석해도 같은 풀로 구워진다. 굽기 툴에만 쓰이고 런타임은 읽지 않는다.</para>
        /// </summary>
        public Pattern[] patternPool;

        /// <summary>
        /// 이 곡의 <b>만점</b>. 0 이하면 <c>ScoreDirector.defaultMaxScore</c>로 폴백한다(기존 채보 회귀 0).
        ///
        /// <para><b>왜 곡 에셋인가</b>: 만점은 "이 곡을 완주하면 몇 점인가"라 <b>채보의 성질</b>이다
        /// (<see cref="patternPool"/>이 여기 사는 것과 같은 근거). 씬의 디렉터에 두면 곡을 바꿀 때마다 씬을 고쳐야 한다.</para>
        ///
        /// <para><b>⚠ 이 값을 키워도 등급이 쉬워지지 않는다.</b> 등급은 절대 점수가 아니라 <b>달성 비율</b>로
        /// 갈리므로, 곡별 만점은 화면에 뜨는 숫자만 정한다 — 난이도 높은 곡에 큰 숫자를 주면서
        /// 곡 간 공정성이 유지된다.</para>
        /// </summary>
        public long maxScore;

        /// <summary>level/bpm/beatOffset을 인스펙터에서 직접 고쳐도 이미 구운 entries의 온셋/그룹 구조는 자동으로 바뀌지 않는다 — 굽는 에디터에서 재분석해야 한다.</summary>
        public SongChartEntry[] entries;
    }
}
