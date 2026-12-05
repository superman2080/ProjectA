using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// 문자열 테이블에서 글자를 꺼내는 얇은 창구(docs/Localization). 표시 코드는 이것만 부른다.
/// 테이블 이름은 여기 상수로만 둔다.
/// </summary>
public static class L10n
{
    public const string DialogueTable = "Dialogue";
    public const string SpeakersTable = "Speakers";
    public const string DocumentsTable = "Documents";
    public const string UITable = "UI";

    /// <summary>비었으면 빈 문자열, 아니면 현재 언어의 값.</summary>
    public static string Get(LocalizedString text)
        => text == null || text.IsEmpty ? string.Empty : text.GetLocalizedString();

    /// <summary>화자 ID(<c>kira</c> · <c>ono</c> …)의 표시 이름(<c>Speakers</c> 테이블 <c>speaker.{id}</c>). 비면 빈 문자열.</summary>
    public static string Speaker(string speakerId)
        => string.IsNullOrEmpty(speakerId)
            ? string.Empty
            : LocalizationSettings.StringDatabase.GetLocalizedString(SpeakersTable, SpeakerKey(speakerId));

    public static string SpeakerKey(string speakerId) => "speaker." + speakerId;
}
