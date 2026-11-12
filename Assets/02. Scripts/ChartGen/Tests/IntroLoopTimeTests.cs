using ChartGen;
using NUnit.Framework;

public class IntroLoopTimeTests
{
    [Test]
    public void LocateMapsIntroBoundaryAndLaps()
    {
        Assert.AreEqual((true, 5.0), IntroLoopTime.Locate(5, 16, 120));
        Assert.AreEqual((false, 0.0), IntroLoopTime.Locate(16, 16, 120));     // 경계는 반복부 첫 샘플
        Assert.AreEqual((false, 10.0), IntroLoopTime.Locate(146, 16, 120));   // 반복 2바퀴째
        Assert.AreEqual((false, 10.0), IntroLoopTime.Locate(130, 0, 120));    // 도입부 없음 = 예전 곡
    }
}
