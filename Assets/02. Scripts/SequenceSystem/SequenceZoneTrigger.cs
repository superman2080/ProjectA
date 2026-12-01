using UnityEngine;

namespace SequenceSpace
{
    /// <summary>
    /// 플레이어가 이 자리를 지나면 시퀀스를 재생한다. 브리핑이 <b>화면이 아니라 자리</b>인 이유가 이것이다.
    ///
    /// <para><b>⚠ 그 장소를 처음 열 때만 재생된다.</b> 되돌아가서 또 들으면 대사가 환경음이 되고
    /// 태도 곡선이 죽는다. 그런데 <b>"들었다"를 기록하는 상태를 새로 만들지 않는다</b> —
    /// 시퀀스 자신의 <see cref="UnlockStep"/>이 세우는 플래그를 여기서 그대로 읽는다.
    /// 그래서 저작자는 플래그 이름 하나만 두 곳에 적으면 된다.</para>
    ///
    /// <para><b>⚠ 이 트리거가 재생하는 시퀀스는 <c>holdMode = Keep</c>이어야 한다</b> —
    /// 브리핑은 통로 옆에서 한 줄 하고 물러나는 것이고 이동을 멈추지 않는다.
    /// (<see cref="requireInteract"/>로 여는 대화는 예외다 — 멈춰 서서 보는 장면이라 Overlay/Cutscene을 쓴다.)</para>
    ///
    /// <para><b>상호작용(E)으로 여는 자리</b>(docs/ExploreTutorial): <see cref="requireInteract"/>를 켜면 들어가는 것만으로는
    /// 재생하지 않고, 안에 있는 동안 <see cref="prompt"/>(머리 위 E 키캡)를 보이다가 E를 누르면 재생한다.
    /// 입력은 리그의 <c>InputHandler.OnInteractPressed</c> 하나다(<c>EncounterDirector</c>와 같은 출처).</para>
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class SequenceZoneTrigger : MonoBehaviour
    {
        [SerializeField] private SequenceRunner runner;

        [Tooltip("이 플래그가 이미 서 있으면 재생하지 않는다. 보통 그 시퀀스의 UnlockStep이 세우는 플래그를 적는다.")]
        [SerializeField] private string onceFlag;

        [Tooltip("켜면 들어가서 E를 눌러야 재생한다(사람 · 물건 · 문).")]
        [SerializeField] private bool requireInteract;

        [Tooltip("requireInteract일 때 안에 있는 동안 보일 표시(E 키캡). 카메라를 향해 돈다.")]
        [SerializeField] private GameObject prompt;

        private InputHandler input;
        private bool inside;

        // E 한 번에 시퀀스 하나 — 트리거가 겹쳐도 같은 프레임의 두 번째 재생은 버린다(QA BUG-1).
        private static int lastInteractFrame = -1;

        void Awake()
        {
            if (prompt != null) prompt.SetActive(false);
        }

        private bool Available =>
            runner != null && !runner.IsPlaying &&
            (string.IsNullOrEmpty(onceFlag) || !GameProgress.HasFlag(onceFlag));

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<PlayerExploreMover>() == null) return;
            if (runner == null) return;

            // HasFlag는 빈 이름에 true를 돌려주므로(조건을 안 건 것과 같다) 그 경우는 1회 제한이 없다는 뜻이 된다.
            // 여기서는 반대여야 하므로 빈 이름을 "아직 안 섰다"로 읽는다.
            if (!requireInteract)
            {
                if (Available) runner.Play();
                return;
            }

            inside = true;
            if (input == null) input = ExploreCombatDirector.Instance != null ? ExploreCombatDirector.Instance.InputHandler : null;
            if (input != null) input.OnInteractPressed += HandleInteract;
        }

        private void OnTriggerExit(Collider other)
        {
            if (!requireInteract || other.GetComponentInParent<PlayerExploreMover>() == null) return;
            Leave();
        }

        void OnDisable() => Leave();

        private void Leave()
        {
            inside = false;
            if (input != null) input.OnInteractPressed -= HandleInteract;
            if (prompt != null) prompt.SetActive(false);
        }

        void LateUpdate()
        {
            if (prompt == null || !requireInteract) return;

            bool show = inside && Available;
            if (prompt.activeSelf != show) prompt.SetActive(show);
            if (!show) return;

            Camera cam = Camera.main;
            if (cam != null) prompt.transform.rotation = Quaternion.LookRotation(prompt.transform.position - cam.transform.position);
        }

        private void HandleInteract()
        {
            if (!inside || !Available) return;
            if (Time.frameCount == lastInteractFrame) return;
            lastInteractFrame = Time.frameCount;
            if (prompt != null) prompt.SetActive(false);
            runner.Play();
        }

        private void Reset()
        {
            var collider = GetComponent<Collider>();
            if (collider != null) collider.isTrigger = true;
        }
    }
}
