using Microsoft.Extensions.Time.Testing;

namespace Moq.AutoMock.Generator.Example.MSTest;

[TestClass]
public class ControllerWithTimeProviderTests
{
    [TestMethod]
    public void WithTimeProviders_RegistersMicrosoftProvider()
    {
        AutoMocker mocker = new();
        mocker.WithFakeTimeProvider();
        FakeTimeProvider first = mocker.Get<FakeTimeProvider>();
        Assert.AreSame(first, mocker.Get<TimeProvider>());
        var start = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);

        mocker.WithFakeTimeProvider(start);
        FakeTimeProvider second = mocker.Get<FakeTimeProvider>();

        Assert.AreNotSame(first, second);
        Assert.AreEqual(start, second.GetUtcNow());
        Assert.AreSame(second, mocker.Get<FakeTimeProvider>());
        Assert.AreEqual(start, mocker.CreateInstance<ControllerWithTimeProvider>().GetCurrentTime());
        mocker.WithSystemTimeProvider();
        Assert.AreSame(TimeProvider.System, mocker.Get<TimeProvider>());
    }

    [TestMethod]
    public void CreateInstance_WithFakeTimeProvider_CreatesController()
    {
        AutoMocker mocker = new();

        mocker.WithFakeTimeProvider();

        ControllerWithTimeProvider controller = mocker.CreateInstance<ControllerWithTimeProvider>();

        Assert.IsNotNull(controller);
    }

    [TestMethod]
    public void CreateInstance_WithFakeTimeProvider_UsesControlledTime()
    {
        AutoMocker mocker = new();

        mocker.WithFakeTimeProvider();

        var fakeTimeProvider = mocker.Get<FakeTimeProvider>();
        var startTime = new DateTimeOffset(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
        fakeTimeProvider.SetUtcNow(startTime);

        ControllerWithTimeProvider controller = mocker.CreateInstance<ControllerWithTimeProvider>();

        Assert.AreEqual(startTime, controller.GetCurrentTime());

        fakeTimeProvider.Advance(TimeSpan.FromHours(1));

        Assert.AreEqual(startTime.AddHours(1), controller.GetCurrentTime());
    }
}
