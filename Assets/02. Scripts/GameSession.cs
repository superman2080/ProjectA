using ChartGen;
using UnityEngine;

/// <summary>씬 간 선택된 SongChart를 전달하는 DontDestroyOnLoad 싱글톤.</summary>
public class GameSession : Singleton<GameSession>
{
    /// <summary>SongSelectScene에서 선택한 채보. BattleScene의 ChartPlayer가 읽어 사용한다.</summary>
    public SongChart SelectedChart { get; set; }

    /// <summary>
    /// 마지막으로 완주한 곡의 채점 결과(<c>ScoreDirector</c>가 곡 종료에 쓴다).
    ///
    /// <para><b>⚠ 아직 읽는 쪽이 없다</b> — 결과 화면이 미구현이며, 그 화면이 붙을 진입점이 여기다.
    /// <c>PlayerHealth.OnDepleted</c>가 구독자 없이 서 있는 것과 같은 상태다(§7-6).</para>
    /// </summary>
    public ScoreSpace.ScoreResult LastResult { get; set; }

    /// <summary>
    /// 떠난 탐색 씬의 이름. <b>비어 있으면 자유 연주다</b> — 곡 선택 씬으로 돌아가고
    /// <see cref="GameProgress"/>에 아무것도 기록하지 않는다(CLAUDE.md §9).
    /// </summary>
    public string ReturnScene { get; set; }

    /// <summary>떠난 자리. 돌아오면 여기 선다 — "그 자리에 선 채 세계가 이어진다".</summary>
    public Vector3 ReturnPosition { get; set; }

    /// <summary>떠난 방향(yaw).</summary>
    public float ReturnYaw { get; set; }

    /// <summary>어느 자리였나. 등급 기록의 키이며, 비면 기록하지 않는다.</summary>
    public string EncounterId { get; set; }

    /// <summary>완곡하면 서는 플래그(<c>Encounter.CompleteFlag</c>). 다음 무대의 해금이 이것을 읽는다.</summary>
    public string CompleteFlag { get; set; }

    /// <summary>배경 씬(<c>StageBackground_Stage{N}</c>) 선택에 쓴다.</summary>
    public int StageIndex { get; set; }

    /// <summary>
    /// 이 전투의 스테이지 모드. <b>비어 있으면 씬 <c>ChartPlayer</c>의 인스펙터 값</b>을 쓴다
    /// (<c>SelectedChart ?? debugChart</c>와 같은 관용구).
    /// </summary>
    public ChartGen.StageMode? StageModeOverride { get; set; }

    // ── 탐색 씬 진행(docs/ExploreCombat Step 9) ──
    // 스토리 스테이지를 다녀오면 탐색 씬이 다시 로드된다 — 처치한 탐색 적과 도달한 체크포인트를 여기서 되살린다.
    // ponytail: 메모리라 게임을 껐다 켜면 사라진다. 저장 시스템이 생기면 GameProgress로 옮긴다.

    /// <summary>아래 기록이 속한 탐색 씬. 다른 씬이면 기록을 버린다.</summary>
    public string ExploreScene { get; set; }

    /// <summary>처치한 탐색 적의 enemyId.</summary>
    public System.Collections.Generic.HashSet<string> ExploreKilled { get; } = new System.Collections.Generic.HashSet<string>();

    /// <summary>도달한 체크포인트 index.</summary>
    public System.Collections.Generic.HashSet<int> ExploreReached { get; } = new System.Collections.Generic.HashSet<int>();

    /// <summary>가장 앞으로 도달한 체크포인트 index. 없으면 −1.</summary>
    public int ExploreLastCheckpoint { get; set; } = -1;

    protected override void Awake()
    {
        // 씬을 넘어와 이미 살아있는 인스턴스가 있으면(중복) 자신을 파기한다.
        // Instance 게터가 최초 1회 인스턴스를 캐시하므로, 먼저 깨어난 원본이 유지되고
        // 그 원본의 SelectedChart가 보존된다.
        if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        DontDestroy = true; // base.Awake가 이 값을 보고 DontDestroyOnLoad 처리
        base.Awake();
    }
}
