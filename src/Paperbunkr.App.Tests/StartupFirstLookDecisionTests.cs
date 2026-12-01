using System;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Tests;

public class StartupFirstLookDecisionTests
{
    private static readonly Version V030 = new(0, 3, 0, 0);

    [Fact]
    public void FreshInstall_IsWelcome()
    {
        Assert.Equal(MainViewModel.StartupFirstLook.Welcome,
            MainViewModel.DecideFirstLook(welcomeScreenShown: false, lastRunVersion: null, V030));
    }

    [Fact]
    public void WelcomeSeen_NoPriorVersion_IsUpdateCheck()
    {
        Assert.Equal(MainViewModel.StartupFirstLook.UpdateCheck,
            MainViewModel.DecideFirstLook(welcomeScreenShown: true, lastRunVersion: null, V030));
    }

    [Fact]
    public void WelcomeSeen_OlderLastRun_IsWhatsNew()
    {
        Assert.Equal(MainViewModel.StartupFirstLook.WhatsNew,
            MainViewModel.DecideFirstLook(welcomeScreenShown: true, lastRunVersion: "0.2.0.0", V030));
    }

    [Fact]
    public void WelcomeSeen_SameLastRun_IsUpdateCheck()
    {
        Assert.Equal(MainViewModel.StartupFirstLook.UpdateCheck,
            MainViewModel.DecideFirstLook(welcomeScreenShown: true, lastRunVersion: "0.3.0.0", V030));
    }

    [Fact]
    public void WelcomeSeen_NewerLastRun_IsUpdateCheck_NotWhatsNew()
    {
        Assert.Equal(MainViewModel.StartupFirstLook.UpdateCheck,
            MainViewModel.DecideFirstLook(welcomeScreenShown: true, lastRunVersion: "0.9.0.0", V030));
    }

    [Fact]
    public void WelcomeSeen_RevisionOnlyBump_IsUpdateCheck()
    {
        Assert.Equal(MainViewModel.StartupFirstLook.UpdateCheck,
            MainViewModel.DecideFirstLook(welcomeScreenShown: true, lastRunVersion: "0.3.0.5", V030));
    }

    [Fact]
    public void WelcomeSeen_GarbageLastRun_IsUpdateCheck()
    {
        Assert.Equal(MainViewModel.StartupFirstLook.UpdateCheck,
            MainViewModel.DecideFirstLook(welcomeScreenShown: true, lastRunVersion: "not-a-version", V030));
    }
}
