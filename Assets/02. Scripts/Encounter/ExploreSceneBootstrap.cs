using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 탐색 씬이 열릴 때 한 번. 떠난 자리로 플레이어를 되돌리고 페이드를 걷는다.
///
/// <para><b>⚠ 되돌린 자리는 대개 그 무대의 트리거 안이다.</b> 그대로 두면 복귀 즉시 같은 곡이
/// 다시 시작되는 무한 루프가 된다 — 그래서 그 자리를 <see cref="EncounterDirector.SuppressUntilExit"/>로
/// 잠그고, 플레이어가 한 번 벗어나야 다시 열린다. <b>이 플랜에서 가장 미묘한 지점이다.</b></para>
/// </summary>
public class ExploreSceneBootstrap : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private PlayerModeDirector modeDirector;
    [SerializeField] private EncounterDirector encounterDirector;

    [Tooltip("이 씬의 모든 Encounter. 복귀한 자리를 찾고 일렁임을 갱신한다.")]
    [SerializeField] private Encounter[] encounters;

    [Tooltip("전투 일습(플레이어 포함) 씬. 탐색 씬이 열릴 때 가산으로 올린다(docs/ExploreCombat Step 2). 비우면 올리지 않는다.")]
    [SerializeField] private string combatRigScene = "CombatRig";

    [Tooltip("이 씬의 진행(체크포인트·처치 기록). 비우면 탐색 전투 진행이 꺼진다.")]
    [SerializeField] private ExploreSceneDirector exploreSceneDirector;

    [Tooltip("켜면 리그에 딸린 무대(CombatRig의 Combat/Stage — 도장 세트 · 조명 · 카메라 경계)를 끈다. 자기 세트를 가진 탐색 씬(튜토리얼 골목 · 술집)용.")]
    [SerializeField] private bool hideRigStage;

    private IEnumerator Start()
    {
        // 씬의 첫 프레임이 새어 보이지 않게 먼저 덮는다(전투 씬에서 이미 덮인 채로 왔으면 무해하다).
        ScreenFader fader = ScreenFader.Instance;
        fader?.CoverInstantly();

        yield return LoadCombatRig();
        BindRig();

        bool returning = GameSession.Instance != null && GameSession.Instance.ReturnScene == gameObject.scene.name;
        Encounter returned = RestoreReturnPosition();
        exploreSceneDirector?.Initialize(placePlayerAtStart: !returning);

        // 등급이 바뀌었을 수 있으므로 전부 다시 판단한다(Encounter.Start보다 뒤일 수도 있다).
        foreach (Encounter encounter in encounters)
        {
            if (encounter != null) encounter.ApplyShimmer();
        }

        if (returned != null) encounterDirector?.SuppressUntilExit(returned);

        modeDirector?.SetMode(PlayerMode.Explore);

        if (fader != null) yield return fader.FadeIn();
    }

    /// <summary>
    /// 리그를 가산 로드한다(이미 올라와 있으면 건너뛴다). 씬에 두는 것이 아니라 올리는 이유는 일습을 한 벌로 두기 위해서다.
    /// </summary>
    private IEnumerator LoadCombatRig()
    {
        if (string.IsNullOrEmpty(combatRigScene) || SceneManager.GetSceneByName(combatRigScene).isLoaded) yield break;

        if (!Application.CanStreamedLevelBeLoaded(combatRigScene))
        {
            Debug.LogError($"[ExploreSceneBootstrap] 리그 씬 '{combatRigScene}'을 찾을 수 없습니다 - Build Settings에 등록됐는지 확인하세요.", this);
            yield break;
        }

        yield return SceneManager.LoadSceneAsync(combatRigScene, LoadSceneMode.Additive);
    }

    /// <summary>리그의 플레이어·모드·입력을 이 씬의 배선 빈칸에 잇는다.</summary>
    private void BindRig()
    {
        var combat = ExploreCombatDirector.Instance;
        if (combat == null) return;

        if (hideRigStage)
        {
            Scene rig = SceneManager.GetSceneByName(combatRigScene);
            if (rig.isLoaded)
                foreach (GameObject root in rig.GetRootGameObjects())
                {
                    Transform stage = root.name == "Combat" ? root.transform.Find("Stage") : null;
                    if (stage != null) stage.gameObject.SetActive(false);
                }
        }

        if (player == null) player = combat.Player;
        if (modeDirector == null) modeDirector = combat.ModeDirector;
        encounterDirector?.Bind(combat.Player, combat.ModeDirector, combat.InputHandler);

        // 이 씬의 시퀀스는 플레이어 · 입력을 인스펙터로 못 잇는다(리그가 다른 씬이다) — 여기서 한 번 잇는다.
        foreach (var runner in FindObjectsByType<SequenceSpace.SequenceRunner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (runner.gameObject.scene == gameObject.scene) runner.BindRig(combat.Player, combat.ModeDirector, combat.InputHandler);
        }
        foreach (var stand in FindObjectsByType<CutsceneDouble>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (stand.gameObject.scene == gameObject.scene) stand.BindPlayer(combat.Player);
        }
    }

    /// <summary>복귀 정보가 이 씬을 가리키면 플레이어를 그 자리에 세우고, 그 자리의 무대를 돌려준다.</summary>
    private Encounter RestoreReturnPosition()
    {
        GameSession session = GameSession.Instance;
        if (session == null || string.IsNullOrEmpty(session.ReturnScene)) return null;
        if (session.ReturnScene != gameObject.scene.name) return null;

        if (player != null)
        {
            player.SetPositionAndRotation(session.ReturnPosition, Quaternion.Euler(0f, session.ReturnYaw, 0f));
        }

        Encounter returned = FindEncounter(session.EncounterId);

        // 한 번 쓰면 비운다. 남겨 두면 이 씬을 다음에 열 때도 그 자리로 끌려간다.
        session.ReturnScene = null;

        return returned;
    }

    private Encounter FindEncounter(string encounterId)
    {
        if (string.IsNullOrEmpty(encounterId)) return null;

        foreach (Encounter encounter in encounters)
        {
            if (encounter != null && encounter.EncounterId == encounterId) return encounter;
        }

        return null;
    }
}
