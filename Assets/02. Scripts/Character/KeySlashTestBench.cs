using System.Collections;
using System.Collections.Generic;
using EnemySpace;
using PatternSpace;
using SliceSpace;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 키 베기 확인용 테스트 벤치(<c>KeySlashTest</c> 씬). 채보·판정 없이 키 1~9를 누를 때마다
/// 플레이어 베기와 적 맞는 클립을 낸다 — 런타임의 <c>EnemyDirector.PlayKeyReaction</c>과 같은 계산(<see cref="KeySlashPlayback"/>).
/// 모든 입력을 정타로 친다.
///
/// <para>콤보(docs/ComboPattern): 드롭다운에서 콤보 패턴을 골라 버튼을 누르면 노드를 순서대로 정타로 쳐 자동 재생한다.
/// 다음 노드는 앞 노드 트림 구간이 끝나는 순간에 친다(콤보 조각은 앞 클립의 End에서 이어진다).</para>
///
/// <para>방어 모드(docs/KeyGuard): 화면 왼쪽 아래 토글을 켜면 키 입력을 방어 패턴(<see cref="guardPattern"/>)의 입력으로 친다 —
/// 플레이어는 막기 변주(없으면 세트의 기본 방어 동작), 적은 막기 변주의 적 클립 — 없으면 그 키의 베기 클립을 적이 휘두른다
/// (벤치 전용, 게임은 적 합 그대로).</para>
/// </summary>
public class KeySlashTestBench : MonoBehaviour
{
    [SerializeField] private InputHandler input;
    [SerializeField] private CharacterActionPlayer player;
    [SerializeField] private EnemyView enemy;
    [SerializeField] private KeySlashSet keySlashSet;

    [Header("절단 확인")]
    [Tooltip("벤치 적의 정의 — 콤보 마지막 칼에서 이 정의의 절단 세트를 런타임과 같은 규칙(SliceMatch)으로 골라 시체로 교체한다.")]
    [SerializeField] private EnemyDefinition enemyDefinition;
    [Tooltip("EnemyDirector.slicePositionWeight와 같은 값.")]
    [SerializeField] private float slicePositionWeight = 60f;
    [Tooltip("시체를 보여 주는 시간(초). 지나면 시체를 치우고 적을 다시 세운다.")]
    [SerializeField] private float corpseHold = 2.5f;

    private GameObject corpse;   // 시체가 있는 동안 non-null(배치 고정 판정용)
    private readonly List<GameObject> corpses = new List<GameObject>();
    private readonly List<GameObject> corpsePieces = new List<GameObject>();   // Launch가 부모에서 떼므로 따로 든다
    private Coroutine cutRoutine;

    [Tooltip("배속 계산용 BPM(박 길이 안에 베기가 끝나도록 올린다). 0이면 저작 배속 그대로. 키 입력에만 쓴다.")]
    [SerializeField] private float bpm = 120f;

    [Header("콤보 자동 재생")]
    [SerializeField] private TMP_Dropdown comboDropdown;
    [SerializeField] private Button comboPlayButton;

    [Tooltip("씬 시작에 채운다(에디터: 콤보 변주가 있는 Pattern 에셋 전부). 빌드에서는 여기 넣어 둔 것만 쓴다.")]
    [SerializeField] private List<Pattern> combos = new List<Pattern>();

    [Header("방어 모드")]
    [Tooltip("방어 모드에서 키 입력의 템플릿이 되는 방어 패턴(Attacker.Enemy). 비면 에디터가 Templates에서 이름에 Block이 든 방어 패턴을 찾는다.")]
    [SerializeField] private Pattern guardPattern;
    [SerializeField] private bool guardMode;

    [Header("결투 거리")]
    [Tooltip("플레이어–적 간격(m). 적은 제자리, 플레이어가 결투 축 위에서 움직인다(런타임과 같은 모델). " +
             "화면 왼쪽 아래 슬라이더로도 바꾼다. 콤보 재생 중 노드 커브가 있으면 커브가 이기고, 커브가 빈 구간은 이 값이다.")]
    [SerializeField] private float duelGap = 1.5f;
    [SerializeField] private Vector2 duelGapRange = new Vector2(0.3f, 6f);

    // 판정 창 근사(씬 PatternHandler.goodWindow 기본값) — 노드 끝 = 입력 + 판정 창 + ImpactOffset(docs/DuelDistanceCurve/Plan_NodeDuelCurve D2).
    private const float GoodWindowApprox = 0.1f;

    private Vector3 duelAxis = Vector3.forward;   // 플레이어 → 적(평면)
    private float groundY;
    private Pattern curvePattern;                  // 노드 커브를 구동 중인 콤보. null이면 슬라이더 간격 고정
    private float curveImpactTime;
    private float[] curveNodeEndRel;
    private string curveStatus = "";

    // PatternHandler와 같은 규칙 — 같은 키 연속 입력만 다음 변주, 다른 키가 끼면 0.
    private int lastKey = -1;
    private int streak;
    private Coroutine comboRoutine;

    [Header("이펙트 · 소리")]
    [Tooltip("SfxManager·SoundManager가 든 Managers 프리팹. 씬에 없으면 시작할 때 띄운다(에디터는 비워도 경로로 찾는다).")]
    [SerializeField] private GameObject managersPrefab;
    [Tooltip("칼날 노드 이름(PlayerWeapon 앵커). 같은 이름이 2단이라 렌더러가 달린 쪽을 고른다.")]
    [SerializeField] private string bladeNodeName = "Weapon_Katana_01_Blade";

    // 패턴 이펙트 큐 발사는 런타임 PatternEffectDirector를 단독 모드로 띄워 그대로 쓴다(앵커·풀·소리 경로 공유).
    // 예약·조건 판단만 여기서 한다 — 모든 입력이 정타라 패턴 결과는 '성공'이다.
    private PatternEffectDirector effects;

    private struct Shot
    {
        public float time;
        public PatternEffectCue cue;   // null이면 sfx 트리거
        public bool impactSfx;         // 공용 임팩트음(PatternImpact) — 패턴에 소리 큐가 없을 때만
        public bool nodeImpact;        // 다음 입력이 앞 베기를 끊으면 버린다(PatternEffectDirector와 같은 규칙)
    }

    private readonly List<Shot> shots = new List<Shot>();

    void Awake()
    {
        // 소리: Managers가 없으면 SfxManager.Instance가 카탈로그 빈 인스턴스를 만들어 조용히 무음이 된다(CLAUDE.md §10).
        if (FindObjectOfType<SfxManager>() == null)
        {
#if UNITY_EDITOR
            if (managersPrefab == null)
                managersPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/03. Prefabs/Managers.prefab");
#endif
            if (managersPrefab != null) Instantiate(managersPrefab);
        }
    }

    /// <summary>이펙트 디렉터를 단독 모드로 띄운다 — 비활성 상태로 붙이고 설정한 뒤 켠다(OnEnable이 핸들러를 찾기 전에).</summary>
    private void SetupEffects()
    {
        if (player == null || enemy == null) return;

        // 게임과 같은 앵커 — 플레이어 프리팹의 ImpactAnchor(플레이어 자식, 로컬 (0,0,1), 회전 없음). 툴 프리뷰도 같은 규약이다.
        // ⚠ 적 자식으로 만들면 적이 플레이어를 마주 보므로 회전이 180° 뒤집혀 rotationOffset·positionOffset이 전부 반대로 나온다.
        Transform anchor = null;
        foreach (var t in player.GetComponentsInChildren<Transform>(true))
            if (t.name == "ImpactAnchor") { anchor = t; break; }

        if (anchor == null)
        {
            anchor = new GameObject("[BenchImpactAnchor]").transform;
            anchor.SetParent(player.transform, false);
            anchor.localPosition = Vector3.forward;
        }

        Transform blade = null;
        foreach (var t in player.GetComponentsInChildren<Transform>(true))
        {
            if (!t.name.Contains(bladeNodeName)) continue;
            blade ??= t;
            if (t.GetComponentInChildren<Renderer>() != null) { blade = t; break; }
        }

        var go = new GameObject("[BenchPatternEffects]");
        go.SetActive(false);
        effects = go.AddComponent<PatternEffectDirector>();
        effects.ConfigureStandalone(player.transform, blade, anchor, enemy.transform);
        go.SetActive(true);
    }

    void Update()
    {
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            if (Time.time < shots[i].time) continue;
            var shot = shots[i];
            shots.RemoveAt(i);

            if (shot.impactSfx) SfxManager.Instance.Play(SfxTrigger.PatternImpact);
            else if (effects != null) effects.FireCue(shot.cue);
        }
    }

    /// <summary>
    /// 콤보 시작에 패턴 시각 큐(PatternStart·Node·LastNode·Impact …)를 예약한다 — 런타임 <c>HandlePatternQueued</c>와 같은 계산.
    /// 벤치는 전부 정타라 패턴 결과가 성공이다: <c>Always</c>·<c>Success</c>만 뜬다(<c>Parry</c>·<c>Evade</c>는 실패 반응이라 안 뜬다).
    /// </summary>
    private void ScheduleTimedCues(Pattern combo, float[] nodeTimes)
    {
        float first = nodeTimes[0], last = nodeTimes[nodeTimes.Length - 1];
        float deadline = last + GoodWindowApprox;

        if (combo.EffectCues != null)
        {
            foreach (var cue in combo.EffectCues)
            {
                if (cue == null || !cue.IsUsable || cue.IsEventDriven || !cue.IsConditionValidForTiming) continue;
                if (cue.Condition != EffectCondition.Always && cue.Condition != EffectCondition.Success) continue;

                float time = cue.ResolveTime(first - ExposureApprox, first, last, deadline, nodeTimes, combo.ImpactOffset);
                if (!cue.IsTimingValid(time, last)) continue;
                shots.Add(new Shot { time = time, cue = cue });
            }
        }

        // 공용 임팩트음은 패턴이 소리를 직접 들고 있지 않을 때만(§7 — 겹치면 한 소리로 뭉친다).
        if (!combo.HasSfxCue) shots.Add(new Shot { time = deadline + combo.ImpactOffset, impactSfx = true });
    }

    // 링 노출 시간 근사(PatternHandler.exposureDuration 기본값) — PatternStart 큐의 기준점.
    private const float ExposureApprox = 0.5f;

    /// <summary>
    /// 노드 입력 하나의 이펙트·소리 — 런타임과 같은 규칙: 판정음(정타 = Perfect), 합 큐(NodeHit, 마지막 노드 제외)는 지금,
    /// 칼 닿는 순간 큐(NodeImpact)는 그 칼의 <paramref name="impactAt"/>에. 앞 입력의 아직 안 뜬 NodeImpact는 버린다(그 베기는 끊겼다).
    /// </summary>
    private void FireNodeEffects(KeySlashInfo info, float impactAt)
    {
        shots.RemoveAll(s => s.nodeImpact);
        SfxManager.Instance.Play(SfxTrigger.Perfect);

        var cues = info.Template != null ? info.Template.EffectCues : null;
        if (cues == null || effects == null) return;

        foreach (var cue in cues)
        {
            if (cue == null || !cue.IsUsable || !cue.IsConditionValidForTiming || !cue.AppliesToNode(info.NodePosition)) continue;

            if (cue.Timing == EffectTiming.NodeHit && !info.IsLastNode && !cue.NeedsOutcome)
                effects.FireCue(cue);
            else if (cue.Timing == EffectTiming.NodeImpact && cue.MatchesNode(true) && !float.IsNaN(impactAt))
                shots.Add(new Shot { time = impactAt + cue.TimeOffset, cue = cue, nodeImpact = true });
        }
    }

    void OnEnable()
    {
        if (input != null) input.OnKeyPressed += HandleKey;
        if (comboPlayButton != null) comboPlayButton.onClick.AddListener(PlaySelectedCombo);
        if (comboDropdown != null) comboDropdown.onValueChanged.AddListener(SelectFormation);
    }

    void OnDisable()
    {
        if (input != null) input.OnKeyPressed -= HandleKey;
        if (comboPlayButton != null) comboPlayButton.onClick.RemoveListener(PlaySelectedCombo);
        if (comboDropdown != null) comboDropdown.onValueChanged.RemoveListener(SelectFormation);
    }

    void Start()
    {
        SetupEffects();

        if (player != null && enemy != null)
        {
            Vector3 toEnemy = Vector3.ProjectOnPlane(enemy.transform.position - player.transform.position, Vector3.up);
            if (toEnemy.sqrMagnitude > 1e-6f) duelAxis = toEnemy.normalized;
            groundY = player.transform.position.y;
            enemyHome = enemy.transform.position;
        }

#if UNITY_EDITOR
        combos.Clear();
        // 콤보 폴더만 본다(ComboFinder.ComboFolder와 같은 경로) — 전체를 읽으면 다른 패턴들의 OnValidate 경고가 쏟아진다.
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Pattern", new[] { "Assets/04. Datas/Patterns/Templates/Combos" }))
        {
            var p = UnityEditor.AssetDatabase.LoadAssetAtPath<Pattern>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (p != null && p.HasCombo) combos.Add(p);
        }
        // ponytail: 이름(Block)으로 거른다 — Templates 전체를 읽으면 OnValidate 경고가 쏟아진다. 방어 패턴 이름 규칙이 바뀌면 guardPattern을 직접 꽂는다.
        if (guardPattern == null)
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("Block t:Pattern", new[] { "Assets/04. Datas/Patterns/Templates" }))
            {
                var p = UnityEditor.AssetDatabase.LoadAssetAtPath<Pattern>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (p != null && p.Attacker == Attacker.Enemy) { guardPattern = p; break; }
            }
#endif
        if (comboDropdown == null) return;
        comboDropdown.ClearOptions();
        var names = new List<string>();
        foreach (var c in combos) names.Add(c.name);
        comboDropdown.AddOptions(names);
        SelectFormation(comboDropdown.value);
    }

    private void HandleKey(int key)
    {
        if (key < 0 || key >= KeySlashSet.KeyCount || keySlashSet == null) return;
        StopCombo();
        var template = guardMode ? guardPattern : null;
        Slash(new KeySlashInfo(key, NextPressCount(key), KeySlashKind.Matched, template, 0, false, float.NaN, bpm));
    }

    private void PlaySelectedCombo()
    {
        if (comboDropdown == null || comboDropdown.value < 0 || comboDropdown.value >= combos.Count) return;
        StopCombo();
        comboRoutine = StartCoroutine(PlayCombo(combos[comboDropdown.value]));
    }

    private void StopCombo()
    {
        if (comboRoutine != null) StopCoroutine(comboRoutine);
        comboRoutine = null;
        curvePattern = null;
        shots.Clear();   // 끊긴 콤보의 남은 이펙트·임팩트음이 뒤늦게 뜨지 않게
    }

    /// <summary>콤보 노드 간격(앞 노드 트림 길이 / 배속) — 재생 루프와 커브 구동이 같은 값을 쓴다.</summary>
    private float NodeInterval(Pattern combo, int node)
    {
        var variant = combo.ComboVariantAt(node);
        return variant != null ? variant.clip.ResolvedDuration / variant.clip.Speed : 60f / Mathf.Max(bpm, 1f);
    }

    private float[] NodeTimesOf(Pattern combo, float start)
    {
        var nodeTimes = new float[combo.AllData.Count];
        for (int i = 0; i < nodeTimes.Length; i++) { nodeTimes[i] = start; start += NodeInterval(combo, i); }
        return nodeTimes;
    }

    private IEnumerator PlayCombo(Pattern combo)
    {
        int nodes = combo.AllData.Count;

        // 노드 시각 — 아래 루프가 치는 순간과 같다. 커브·패턴 시각 큐·마지막 노드 정렬이 같이 쓴다.
        var nodeTimes = NodeTimesOf(combo, Time.time);
        float deadline = nodeTimes[nodes - 1] + GoodWindowApprox;

        shots.Clear();
        ScheduleTimedCues(combo, nodeTimes);

        // 노드별 거리·높이 커브 구동. 커브가 없으면 슬라이더 간격 고정.
        if (combo.HasDuelDistanceCurve || combo.HasDuelHeightCurve)
        {
            curvePattern = combo;
            curveNodeEndRel = DuelGap.NodeEndRelOf(nodeTimes);
            curveImpactTime = nodeTimes[nodes - 1] + GoodWindowApprox + combo.ImpactOffset;
        }

        for (int node = 0; node < nodes; node++)
        {
            float interval = NodeInterval(combo, node);
            bool last = node == nodes - 1;
            int key = combo.AllData[node].index;

            // BPM 0 + 다음 노트 = 트림 끝 → 저작 배속 그대로 재생된다(KeySlashPlayback.Window).
            // 마지막 노드는 런타임처럼 절단 순간(Deadline + ImpactOffset)에 칼이 닿도록 정렬한다 — Impact 이펙트·임팩트음과 같은 순간.
            var info = new KeySlashInfo(key, NextPressCount(key), KeySlashKind.Matched, combo, node, last, last ? deadline : float.NaN,
                                        0f, last ? float.NaN : Time.time + interval);
            float impactAt = Slash(info);
            if (last) cutRoutine = StartCoroutine(CutAt(info, impactAt));
            else yield return new WaitForSeconds(interval);
        }
        comboRoutine = null;
    }

    /// <summary>
    /// 플레이어 자리를 매 프레임 정한다 — 적은 제자리, 플레이어만 결투 축 위에서(런타임 PlayerCombatMover와 같은 모델).
    /// LateUpdate인 이유: 클립·다른 컴포넌트가 같은 프레임에 위치를 건드려도 이 값이 이긴다.
    /// </summary>
    void LateUpdate()
    {
        if (player == null || enemy == null) return;

        float gap = duelGap;
        float height = 0f;
        curveStatus = "";

        if (curvePattern != null)
        {
            float rel = Time.time - curveImpactTime;
            gap = curvePattern.DuelGapAt(rel, duelGap, curveNodeEndRel);
            height = curvePattern.DuelHeightAt(rel, curveNodeEndRel);
            int owner = DuelGap.OwnerOf(curveNodeEndRel, rel);
            curveStatus = $"커브 구동: {curvePattern.name} 노드 {owner} (노드 기준 {rel - curveNodeEndRel[owner]:+0.00;-0.00;0.00}s) · 높이 {height:0.00}m";

            // 커브가 끝나면 끝 값에 홀드된 채 남는다 — 다음 입력·재생이 슬라이더 간격으로 되돌린다.
            if (comboRoutine == null && rel > curvePattern.DuelCurveEndTime(curveNodeEndRel) + 0.5f) curveStatus += " · 종료(홀드)";
        }

        if (corpse == null) PlaceFormation();
        Vector3 position = enemyHome - duelAxis * gap;
        position.y = groundY + height;
        player.transform.position = position;
        lastGap = gap;
    }

    private float lastGap;

    // 교전 배치(docs/PatternMultiTarget) — 드롭다운에서 고른 패턴의 engageOffsets만큼 적을 세운다.
    // 벤치 적이 0번(대표), 나머지는 그 복제다. 자리는 런타임과 같은 EngageSlots.Resolve(원점 = 임팩트 순간 플레이어 자리).
    private readonly List<EnemyView> extraEnemies = new List<EnemyView>();
    private Vector3 enemyHome;            // 대표 적의 결투 기준점(EnemyDirector의 plan.EnemyPosition) — 플레이어는 이것을 기준으로 선다
    private Pattern formationPattern;

    private IEnumerable<EnemyView> Enemies()
    {
        if (enemy != null) yield return enemy;
        foreach (var e in extraEnemies) if (e != null) yield return e;
    }

    private void SelectFormation(int index)
    {
        formationPattern = index >= 0 && index < combos.Count ? combos[index] : null;
        int want = formationPattern != null ? formationPattern.EngagedCount - 1 : 0;
        if (enemy == null) want = 0;

        while (extraEnemies.Count > want)
        {
            int last = extraEnemies.Count - 1;
            if (extraEnemies[last] != null) Destroy(extraEnemies[last].gameObject);
            extraEnemies.RemoveAt(last);
        }
        while (extraEnemies.Count < want)
        {
            var clone = Instantiate(enemy.gameObject, enemy.transform.parent);
            clone.name = $"{enemy.name} ({extraEnemies.Count + 1})";
            clone.SetActive(true);
            extraEnemies.Add(clone.GetComponent<EnemyView>());
        }
    }

    /// <summary>적들을 자리에 세운다 — 간격 슬라이더·커브의 임팩트 간격을 따라 매 프레임.</summary>
    private void PlaceFormation()
    {
        var offsets = formationPattern != null ? formationPattern.EngageOffsets : null;
        // 콤보 재생 중(커브 구동)엔 임팩트 간격 기준 — 플레이어가 움직여도 적은 고정. 쉬는 동안엔 지금 플레이어 자리(슬라이더 간격)가 원점이다.
        float impactGap = curvePattern != null ? curvePattern.DuelGapAt(0f, duelGap, curveNodeEndRel) : duelGap;
        Vector3 origin = enemyHome - duelAxis * impactGap;

        int i = 0;
        foreach (var view in Enemies())
        {
            Vector3 slot = EngageSlots.Resolve(offsets, i++, origin, duelAxis, impactGap);
            slot.y = enemyHome.y;
            view.transform.position = slot;
            Vector3 toPlayer = Vector3.ProjectOnPlane(origin - slot, Vector3.up);
            if (toPlayer.sqrMagnitude > 1e-6f) view.transform.rotation = Quaternion.LookRotation(toPlayer);
        }
    }

    void OnGUI()
    {
        // 화면 높이 1080 기준으로 키운다 — 씬 Canvas UI(800×150 드롭다운)와 비슷한 크기로 보이게.
        float scale = Screen.height / 1080f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float width = 900f, top = 1080f - 170f;

        var label = new GUIStyle(GUI.skin.label) { fontSize = 28 };
        GUI.Label(new Rect(20f, top, width, 40f),
                  $"결투 거리 {duelGap:0.00}m (지금 {lastGap:0.00}m)" + (curveStatus.Length > 0 ? "" : " — 키 1~9 · 콤보 재생 모두 이 간격"), label);

        float picked = GUI.HorizontalSlider(new Rect(20f, top + 50f, width, 40f), duelGap, duelGapRange.x, duelGapRange.y);
        duelGap = Mathf.Round(picked * 20f) / 20f;   // 0.05m 단위

        if (curveStatus.Length > 0)
            GUI.Label(new Rect(20f, top + 95f, 1600f, 40f), curveStatus, label);

        var toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 28 };
        string guardName = guardPattern != null ? guardPattern.name : "방어 패턴 없음";
        guardMode = GUI.Toggle(new Rect(20f, top - 50f, width, 40f), guardMode, $" 방어 모드 ({guardName}) — 키 1~9", toggle) && guardPattern != null;
    }

    private int NextPressCount(int key)
    {
        streak = key == lastKey ? streak + 1 : 0;
        lastKey = key;
        return streak;
    }

    /// <returns>칼이 닿는 시각(클립이 없으면 NaN).</returns>
    private float Slash(KeySlashInfo info)
    {
        ClearCut();
        if (player != null) player.PlayKeySlash(info);
        foreach (var view in Enemies()) view.CancelPendingKeyReaction();   // 새 입력이 앞선 베기를 끊는다(EnemyDirector와 같은 규칙)

        var variant = keySlashSet.Resolve(info);
        // 방어: 막기 변주의 적 클립 → 없으면 그 키의 베기 클립(플레이어 공격 모션)을 적이 휘두른다.
        // ⚠ 벤치 전용 미리보기 — 게임(EnemyDirector.PlayKeyReaction)은 적 클립이 없으면 적 합 그대로다.
        bool guard = KeySlashSet.IsGuard(info);
        var hitClip = guard ? (variant != null && variant.HasEnemyClip ? variant.enemyClip : keySlashSet.Resolve(info.PointIndex, info.PressCount)?.clip)
                            : keySlashSet.HitClipOf(variant);
        if (hitClip != null && !hitClip.IsUsable) hitClip = null;
        string tag = (guard ? "[방어] " : "") + (info.Template != null ? $"[{info.Template.name} 노드 {info.NodePosition}] " : "");

        float now = Time.time;
        bool hasClip = variant?.clip != null && variant.clip.IsUsable;
        var play = hasClip ? KeySlashPlayback.Resolve(variant.clip, info, now, Time.deltaTime) : default;
        FireNodeEffects(info, hasClip ? play.ImpactAt : float.NaN);

        if (enemy == null || hitClip == null || !hasClip)
        {
            Debug.Log($"[KeySlashTestBench] {tag}키 {info.PointIndex + 1} #{info.PressCount}: {variant?.clip?.Clip?.name} / 적 클립 없음", this);
            return hasClip ? play.ImpactAt : float.NaN;
        }

        KeySlashPlayback.ResolveEnemy(hitClip, play, now, out float speed, out float skip, out float delay);
        foreach (var view in Enemies()) view.PlayKeyReaction(hitClip, speed, skip, delay);   // 교전 적 전원이 맞는다(런타임 PlayKeyReaction과 같다)

        Debug.Log($"[KeySlashTestBench] {tag}키 {info.PointIndex + 1} #{info.PressCount}: {variant.clip.Clip?.name} / {hitClip.Clip?.name} " +
                  $"x{speed:0.00} 칼 +{(play.ImpactAt - now) * 1000f:0}ms 적 시작 +{delay * 1000f:0}ms", this);
        return play.ImpactAt;
    }

    /// <summary>
    /// 콤보 마지막 칼이 닿는 순간 적을 시체로 교체한다 — 세트 선택은 <c>EnemyDirector.ResolveDeathSet</c>와 같은 규칙
    /// (변주의 정의별 면 → 없으면 패턴 결정타 면 → 못 고르면 기본 세트). 고른 세트와 점수를 로그로 남긴다.
    /// </summary>
    private IEnumerator CutAt(KeySlashInfo info, float impactAt)
    {
        if (enemy == null || enemyDefinition == null) yield break;
        if (!float.IsNaN(impactAt)) yield return new WaitForSeconds(Mathf.Max(0f, impactAt - Time.time));

        // 벤치는 전부 정타 — 콤보면 노드 전체 칼질의 면이 먼저다(docs/ComboAllCuts, EnemyDirector.ResolveDeathSet과 같은 순서).
        var variant = keySlashSet.Resolve(info);
        string kind = "전체 칼질 면";
        var planes = info.Template != null && info.Template.HasCombo ? info.Template.ComboAllPlanesFor(enemyDefinition) : null;
        var set = Match(planes, out float best);
        if (planes != null && best > EnemyDirector.ComboAllMaxScore) planes = null;   // 그 면으로 구운 세트가 없다 — 아래로(QA BUG-1)

        if (planes == null) { planes = variant?.PlanesFor(enemyDefinition); kind = "마지막 노드 면"; }
        if (planes == null && info.Template != null && info.Template.HasBladePlane) { planes = new[] { info.Template.BladePlane }; kind = "패턴 결정타 면"; }
        if (kind != "전체 칼질 면") set = Match(planes, out best);

        string source = planes == null ? "면 없음 → 기본 세트" : $"{kind} {planes.Length}장, 점수 {best:0.0}";
        if (set == null) set = enemyDefinition.DeathSliceSet;
        Debug.Log($"[KeySlashTestBench] 절단 [{info.Template?.name}] {enemyDefinition.name}: {(set != null ? set.name : "세트 없음")} ({source})", set);

        if (set == null || !set.Skinned || set.CorpsePrefab == null) yield break;

        foreach (var target in new List<EnemyView>(Enemies()))
        {
            var body = Instantiate(set.CorpsePrefab);
            corpses.Add(body);
            corpse ??= body;
            var view = body.GetComponent<CorpseView>();
            var source2 = target.SourceSkinned;
            foreach (var piece in body.GetComponentsInChildren<SlicePiece>(true)) corpsePieces.Add(piece.gameObject);
            if (view != null)
            {
                view.AdoptPose(target.transform, source2 != null ? source2.bones : null);
                view.Burst(2.5f, 180f, LayerMask.NameToLayer("SlicePiece"), null);
            }
            target.gameObject.SetActive(false);
        }

        yield return new WaitForSeconds(corpseHold);
        ClearCut();
    }

    /// <summary>정의의 절단 세트 중 가장 가까운 것(EnemyDirector.MatchDeathSet과 같은 계산). 면이 없으면 null.</summary>
    private SliceSet Match(SlicePlane[] planes, out float best)
    {
        SliceSet set = null;
        best = float.MaxValue;
        if (planes == null || enemyDefinition.DeathSliceSets == null) return null;

        foreach (var candidate in enemyDefinition.DeathSliceSets)
        {
            if (candidate == null || !candidate.IsUsable || !candidate.HasBakedBladePlane) continue;
            float score = SliceMatch.ScoreSet(planes, candidate.MatchPlanes, slicePositionWeight);
            if (score < best) { best = score; set = candidate; }
        }
        return set;
    }

    /// <summary>시체를 치우고 적을 다시 세운다(새 입력·다음 콤보 전에).</summary>
    private void ClearCut()
    {
        if (cutRoutine != null) StopCoroutine(cutRoutine);
        cutRoutine = null;
        foreach (var body in corpses) if (body != null) Destroy(body);
        corpses.Clear();
        corpse = null;
        foreach (var piece in corpsePieces) if (piece != null) Destroy(piece);
        corpsePieces.Clear();
        if (enemy != null && !enemy.gameObject.activeSelf) enemy.gameObject.SetActive(true);
        foreach (var e in extraEnemies) if (e != null && !e.gameObject.activeSelf) e.gameObject.SetActive(true);
    }
}
