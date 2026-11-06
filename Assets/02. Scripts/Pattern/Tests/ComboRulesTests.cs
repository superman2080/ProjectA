using NUnit.Framework;
using PatternSpace;

/// <summary><see cref="ComboRules"/> 검증(docs/ComboPattern Step 6) — 이름 후보 묶기와 다단 클립 노드 구간.</summary>
public class ComboRulesTests
{
    private const float Tolerance = 1e-5f;

    [TestCase("Attack_Combo_01_02_Anim", "Attack_Combo_01", 2)]
    [TestCase("Attack_Combo_03_04_anim", "Attack_Combo_03", 4)]
    [TestCase("Air_Attack_05_In_Anim", "Air_Attack_05", 0)]
    [TestCase("Air_Attack_05_Loop_Anim", "Air_Attack_05", 1)]
    [TestCase("Air_Attack_05_Out_Anim", "Air_Attack_05", 2)]
    [TestCase("Air_Attack_01_Anim", "Air_Attack", 1)]
    [TestCase("LightAttk3", "LightAttk", 3)]
    [TestCase("Combo_10", "Combo", 10)]
    public void SplitsNameIntoPrefixAndOrder(string name, string prefix, int order)
    {
        Assert.IsTrue(ComboRules.TrySplitName(name, out string p, out int o));
        Assert.AreEqual(prefix, p);
        Assert.AreEqual(order, o);
    }

    [TestCase("Unreal Take")]
    [TestCase("ChargeAttk")]
    [TestCase("12")]
    [TestCase("")]
    public void NamesWithoutOrderAreNotCandidates(string name)
    {
        Assert.IsFalse(ComboRules.TrySplitName(name, out _, out _));
    }

    [Test]
    public void GroupsOrderNumericallyNotAlphabetically()
    {
        // _10이 _2 뒤에 와야 한다(문자열 정렬이면 _10 < _2).
        var names = new[] { "Combo_10", "Combo_2", "Other", "Combo_1" };
        var groups = ComboRules.GroupByName(names);

        Assert.AreEqual(1, groups.Count);
        CollectionAssert.AreEqual(new[] { 3, 1, 0 }, groups[0]);
    }

    [Test]
    public void StagesOrderInLoopOut()
    {
        var names = new[] { "Air_Attack_05_Out_Anim", "Air_Attack_05_In_Anim", "Air_Attack_05_Loop_Anim" };
        var groups = ComboRules.GroupByName(names);

        Assert.AreEqual(1, groups.Count);
        CollectionAssert.AreEqual(new[] { 1, 2, 0 }, groups[0]);
    }

    [Test]
    public void SingleMembersAndSeparatePrefixesDoNotGroup()
    {
        var names = new[] { "Attack_Combo_01_01_Anim", "Attack_Combo_02_01_Anim", "Attack_Combo_01_02_Anim", "Swipe_9To1" };
        var groups = ComboRules.GroupByName(names);

        Assert.AreEqual(1, groups.Count);
        CollectionAssert.AreEqual(new[] { 0, 2 }, groups[0]);
    }

    [Test]
    public void SplitSwingsCoversWholeClipWithBoundariesAtPreviousSwingEnd()
    {
        // 칼질 셋: [0.2–0.3] [0.6–0.7] [1.0–1.1], 클립 1.5초.
        var segs = ComboRules.SplitSwings(new[] { 0.2f, 0.6f, 1.0f }, new[] { 0.3f, 0.7f, 1.1f }, new[] { 0.25f, 0.65f, 1.05f }, 1.5f);

        Assert.AreEqual(3, segs.Length);
        Assert.AreEqual(0f, segs[0].Start, Tolerance);
        Assert.AreEqual(0.6f, segs[0].End, Tolerance);
        Assert.AreEqual(0.3f, segs[1].Start, Tolerance);
        Assert.AreEqual(1.0f, segs[1].End, Tolerance);
        Assert.AreEqual(0.7f, segs[2].Start, Tolerance);
        Assert.AreEqual(1.5f, segs[2].End, Tolerance);
        for (int i = 0; i < segs.Length; i++)
        {
            Assert.GreaterOrEqual(segs[i].Impact, segs[i].Start);
            Assert.LessOrEqual(segs[i].Impact, segs[i].End);
        }
    }
}
