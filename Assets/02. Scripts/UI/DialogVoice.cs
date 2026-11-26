using UnityEngine;

/// <summary>
/// 대사 화자 하나의 "목소리" — 글자가 찍힐 때마다 나는 짧은 음(docs/TutorialScenario I-1).
/// 음색은 클립, 음높이·흔들림·빈도는 여기서 정한다. 재생은 <c>SfxManager</c>(Sfx 채널 음량)를 탄다.
/// </summary>
[CreateAssetMenu(menuName = "Dialog/Dialog Voice", fileName = "Voice_New")]
public class DialogVoice : ScriptableObject
{
    [Tooltip("짧은 음(40~80ms). 여럿이면 무작위로 고른다.")]
    [SerializeField] private AudioClip[] clips;

    [Tooltip("기본 음높이(1 = 원음). 높은 목소리 > 1, 낮은 목소리 < 1.")]
    [Range(0.3f, 2.5f)] [SerializeField] private float pitch = 1f;

    [Tooltip("음높이 흔들림(±). 클수록 들뜨거나 초조하게 들린다.")]
    [Range(0f, 0.5f)] [SerializeField] private float pitchJitter = 0.05f;

    [Tooltip("몇 글자마다 한 번 낼지. 1이면 매 글자(시끄럽다), 2가 기본.")]
    [Min(1)] [SerializeField] private int everyNChars = 2;

    [Range(0f, 1f)] [SerializeField] private float volume = 0.6f;

    /// <summary>
    /// <paramref name="visibleIndex"/>번째로 보이는 글자 <paramref name="c"/>가 찍혔다. 빈칸 · 문장부호 · 빈도 밖이면 무음.
    /// </summary>
    public void OnCharacter(int visibleIndex, char c, float volumeScale = 1f)
    {
        if (clips == null || clips.Length == 0) return;
        if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c)) return;
        if (visibleIndex % everyNChars != 0) return;

        var sfx = SfxManager.Instance;
        if (sfx == null) return;

        var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
        sfx.Play(clip, volume * volumeScale, pitch + UnityEngine.Random.Range(-pitchJitter, pitchJitter));
    }
}
