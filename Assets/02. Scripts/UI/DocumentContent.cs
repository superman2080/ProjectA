using UnityEngine;
using UnityEngine.Localization;

/// <summary>
/// 문서(팩스 절연장 · 지령 등) 한 장의 문면 — 사진 하나 + 칸마다 문자열 테이블 키(<c>Documents</c>, docs/Localization).
/// 언어는 테이블이 든다 — 언어를 더해도 이 에셋은 안 바뀐다. 빈 칸은 종이에서 빈 줄이 된다.
/// 칸의 크기 · 자리(글자 위계)는 프리팹 <c>Doc_FaxSheet</c>가 정한다(docs/FaxDocument H).
/// </summary>
[CreateAssetMenu(menuName = "Document/Document Content")]
public class DocumentContent : ScriptableObject
{
    public Sprite photo;

    [Header("크게 — 핵심")]
    public LocalizedString title;
    public LocalizedString name;
    public LocalizedString reason;

    [Header("작게 — 세부")]
    public LocalizedString header;
    public LocalizedString role;
    public LocalizedString details;
    public LocalizedString ruling;
    public LocalizedString place;
    public LocalizedString date;
    public LocalizedString issuer;
}
