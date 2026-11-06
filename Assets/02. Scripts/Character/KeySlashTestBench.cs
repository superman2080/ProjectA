using System.Collections;
using System.Collections.Generic;
using EnemySpace;
using PatternSpace;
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
/// </summary>
public class KeySlashTestBench : MonoBehaviour
{
    [SerializeField] private InputHandler input;
    [SerializeField] private CharacterActionPlayer player;
    [SerializeField] private EnemyView enemy;
    [SerializeField] private KeySlashSet keySlashSet;

    [Tooltip("배속 계산용 BPM(박 길이 안에 베기가 끝나도록 올린다). 0이면 저작 배속 그대로. 키 입력에만 쓴다.")]
    [SerializeField] private float bpm = 120f;

    [Header("콤보 자동 재생")]
    [SerializeField] private TMP_Dropdown comboDropdown;
    [SerializeField] private Button comboPlayButton;

    [Tooltip("씬 시작에 채운다(에디터: 콤보 변주가 있는 Pattern 에셋 전부). 빌드에서는 여기 넣어 둔 것만 쓴다.")]
    [SerializeField] private List<Pattern> combos = new List<Pattern>();

    // PatternHandler와 같은 규칙 — 같은 키 연속 입력만 다음 변주, 다른 키가 끼면 0.
    private int lastKey = -1;
    private int streak;
    private Coroutine comboRoutine;

    void OnEnable()
    {
        if (input != null) input.OnKeyPressed += HandleKey;
        if (comboPlayButton != null) comboPlayButton.onClick.AddListener(PlaySelectedCombo);
    }

    void OnDisable()
    {
        if (input != null) input.OnKeyPressed -= HandleKey;
        if (comboPlayButton != null) comboPlayButton.onClick.RemoveListener(PlaySelectedCombo);
    }

    void Start()
    {
#if UNITY_EDITOR
        combos.Clear();
        // 콤보 폴더만 본다(ComboFinder.ComboFolder와 같은 경로) — 전체를 읽으면 다른 패턴들의 OnValidate 경고가 쏟아진다.
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:Pattern", new[] { "Assets/04. Datas/Patterns/Templates/Combos" }))
        {
            var p = UnityEditor.AssetDatabase.LoadAssetAtPath<Pattern>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (p != null && p.HasCombo) combos.Add(p);
        }
#endif
        if (comboDropdown == null) return;
        comboDropdown.ClearOptions();
        var names = new List<string>();
        foreach (var c in combos) names.Add(c.name);
        comboDropdown.AddOptions(names);
    }

    private void HandleKey(int key)
    {
        if (key < 0 || key >= KeySlashSet.KeyCount || keySlashSet == null) return;
        StopCombo();
        Slash(new KeySlashInfo(key, NextPressCount(key), KeySlashKind.Matched, null, 0, false, float.NaN, bpm));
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
    }

    private IEnumerator PlayCombo(Pattern combo)
    {
        int nodes = combo.AllData.Count;
        for (int node = 0; node < nodes; node++)
        {
            var variant = combo.ComboVariantAt(node);
            float interval = variant != null ? variant.clip.ResolvedDuration / variant.clip.Speed : 60f / Mathf.Max(bpm, 1f);
            bool last = node == nodes - 1;
            int key = combo.AllData[node].index;

            // BPM 0 + 다음 노트 = 트림 끝 → 저작 배속 그대로 재생된다(KeySlashPlayback.Window).
            Slash(new KeySlashInfo(key, NextPressCount(key), KeySlashKind.Matched, combo, node, false, float.NaN,
                                   0f, last ? float.NaN : Time.time + interval));
            if (!last) yield return new WaitForSeconds(interval);
        }
        comboRoutine = null;
    }

    private int NextPressCount(int key)
    {
        streak = key == lastKey ? streak + 1 : 0;
        lastKey = key;
        return streak;
    }

    private void Slash(KeySlashInfo info)
    {
        if (player != null) player.PlayKeySlash(info);
        if (enemy != null) enemy.CancelPendingKeyReaction();   // 새 입력이 앞선 베기를 끊는다(EnemyDirector와 같은 규칙)

        var variant = keySlashSet.Resolve(info);
        var hitClip = keySlashSet.HitClipOf(variant);
        string tag = info.Template != null ? $"[{info.Template.name} 노드 {info.NodePosition}] " : "";
        if (enemy == null || hitClip == null || variant?.clip == null || !variant.clip.IsUsable)
        {
            Debug.Log($"[KeySlashTestBench] {tag}키 {info.PointIndex + 1} #{info.PressCount}: 적 클립 없음", this);
            return;
        }

        float now = Time.time;
        var play = KeySlashPlayback.Resolve(variant.clip, info, now, Time.deltaTime);
        KeySlashPlayback.ResolveEnemy(hitClip, play, now, out float speed, out float skip, out float delay);
        enemy.PlayKeyReaction(hitClip, speed, skip, delay);

        Debug.Log($"[KeySlashTestBench] {tag}키 {info.PointIndex + 1} #{info.PressCount}: {variant.clip.Clip?.name} / {hitClip.Clip?.name} " +
                  $"x{speed:0.00} 칼 +{(play.ImpactAt - now) * 1000f:0}ms 적 시작 +{delay * 1000f:0}ms", this);
    }
}
