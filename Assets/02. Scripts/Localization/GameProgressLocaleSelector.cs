using System;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

/// <summary>
/// 시작 언어 사슬의 첫 고리 — 플레이어가 고른 언어(<see cref="GameProgress.LanguageCode"/>)(docs/Localization).
/// 고른 적이 없으면 <c>null</c>을 돌려 다음 선택기(기본 en)로 넘긴다.
/// 패키지의 PlayerPrefs 선택기를 안 쓰는 이유: PlayerPrefs 창구는 <see cref="GameProgress"/> 하나다(§9).
/// 스팀 발매 때 스팀 언어 선택기는 이것과 기본 선택기 사이에 끼운다.
/// </summary>
[Serializable]
public class GameProgressLocaleSelector : IStartupLocaleSelector
{
    public Locale GetStartupLocale(ILocalesProvider availableLocales)
    {
        string code = GameProgress.LanguageCode;
        return string.IsNullOrEmpty(code) ? null : availableLocales.GetLocale(code);
    }
}
