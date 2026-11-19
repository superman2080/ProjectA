using UnityEngine;

namespace EnemySpace
{
    /// <summary>
    /// 탐색 교전 경로(docs/ExploreCombat Step 6). 스테이지 전투는 "무대에 총원을 풀에서 세우고 줄 세워 벤다"인데,
    /// 탐색 교전은 <b>씬에 이미 서 있는 적</b>을 하나씩 상대한다.
    ///
    /// <para>무대 명단(<c>ring</c>)에는 <b>교전을 기다리는 적</b>만 넣는다 — 기습(§11-8) 후보가 그 명단이라서다.
    /// 지금 상대는 스테이지 경로와 같이 명단에서 빠진 채 <c>currentOpponent</c>에 선다.</para>
    ///
    /// <para><b>⚠ 씬의 적은 풀에서 나온 것이 아니다</b> — 반납은 파괴가 아니라 비활성이다(<see cref="ReleaseEnemy"/>).
    /// 재생성은 그 적을 다시 켜는 것이라 탐색 씬이 든다.</para>
    /// </summary>
    public partial class EnemyDirector
    {
        private bool exploreMode;

        /// <summary>탐색 교전 경로인가. 보충·배회·다음 상대 후보가 꺼진다.</summary>
        public bool ExploreMode => exploreMode;

        /// <summary>남은 체력(대미지 단위). 탐색 교전이 잔여 크기를 정할 때 읽는다.</summary>
        public int HealthOwed => owed;

        /// <summary>
        /// 탐색 교전 경로를 켠다. 리그가 탐색 씬에 올라올 때 한 번.
        /// 프리웜도 여기서 끝낸다 — 교전 순간의 <c>Instantiate</c>는 그대로 판정 손실이다(§5).
        /// </summary>
        public void BeginExploreMode()
        {
            exploreMode = true;
            wanderEnabled = false;
            stageRosterCount = 0;
            spawnedTotal = 0;
            standbyOpponent = null;

            // 공격을 다 쓰고 체력이 남으면 잔여 패턴이 갚는다 — 처치 가능 패턴이 살아남으면 체력을 들고 간다.
            carryResidual = true;
            Prewarm();
        }

        /// <summary>
        /// 무대 중심과 반경을 이 교전의 전투 구역으로 옮긴다. <c>Center</c>는 매번 Transform에서 읽으므로 따라온다.
        /// 교전 <b>사이</b>에만 부른다 — 교전 도중 옮기면 결투 계획과 후퇴 클램프가 어긋난다(§11-2의 표류 버그 부류).
        /// </summary>
        public void SetArena(Vector3 center, float radius)
        {
            if (arenaCenter == null)
            {
                arenaCenter = new GameObject("ExploreArenaCenter").transform;
                arenaCenter.SetParent(transform, false);
            }

            arenaCenter.position = center;
            stageRadius = Mathf.Max(radius, 1f);
        }

        /// <summary>이 적을 지금 상대로 세운다. 다음 <c>BindReservation</c>은 상대가 있으므로 고르지 않고 이어 싸운다.</summary>
        public void EngageExplore(EnemyView view)
        {
            if (view == null) return;

            ring.Remove(view);
            homes.Remove(view);
            if (standbyOpponent == view) standbyOpponent = null;
            view.StopWander();

            var previous = currentOpponent;
            currentOpponent = view;
            if (previous != view) OnOpponentChanged?.Invoke(previous, view);
        }

        /// <summary>교전을 기다리는 적을 명단에 올린다 — 그래야 기습 후보가 된다.</summary>
        public void AddExploreWaiting(EnemyView view)
        {
            if (view != null && !ring.Contains(view) && view != currentOpponent) ring.Add(view);
        }

        /// <summary>적을 탐색 교전에서 뺀다(재생성·사망 재시작). 예약은 <see cref="CancelPending"/>이 따로 버린다.</summary>
        public void RemoveExploreEnemy(EnemyView view)
        {
            if (view == null) return;

            ring.Remove(view);
            homes.Remove(view);
            if (standbyOpponent == view) standbyOpponent = null;
            engagedOpponents.Remove(view);
            if (currentOpponent == view) currentOpponent = null;
        }

        /// <summary>
        /// 교전을 통째로 접는다(사망 재시작). 남은 예약·체력·명단을 비운다 — 무대의 시체·조각은 제 수명대로 사라진다.
        /// </summary>
        public void ResetExploreBout()
        {
            CancelPending();
            ring.Clear();
            homes.Clear();
            standbyOpponent = null;
            ReleaseCurrentOpponent();

            // 체력도 접는다 — HandleAllCleared와 같은 값들이다. 그쪽을 부르지 않는 이유는 DissolveAll이 명단의 적을 지우기 때문이다.
            owed = healthMax = 0;
            healthTracked = false;
            carrying = false;
            dropCarryPending = false;
            pendingHealthSet = null;
            RaiseHealth(EnemyHealthChange.Cleared);
        }
    }
}
