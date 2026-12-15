using System.ComponentModel;
using FoPid.App.Localization;
using FoPid.App.ViewModels;
using FoPid.Core.Model;
using Microsoft.UI.Xaml;
using Xunit;

namespace FoPid.Core.Tests.ViewModels;

public sealed class PortCheckPresentationTests
{
    private static RemediationOption Option(string id) =>
        new(id, "t", "d", null, false, false, RemediationRisk.Low, "c", [$"cmd-{id}"]);

    [Theory]
    [InlineData("TCP_DYNAMIC_RANGE_ABNORMAL", true)]
    [InlineData("MANY_HYPERV_EXCLUSIONS", true)]
    [InlineData("PORT_INSIDE_DYNAMIC_RANGE", false)]
    [InlineData("PORT_IN_TIME_WAIT", false)]
    [InlineData("NOT_ELEVATED", false)]
    public void System_wide_warnings_are_classified_by_id(string id, bool expected) =>
        Assert.Equal(expected, PortCheckViewModel.IsSystemWide(id));

    [Fact]
    public void Cards_exclude_kill_options_keep_stop_service_and_copy_only_shown_commands()
    {
        var cards = PortCheckViewModel.BuildCards(
            [Option("KILL_PROCESS"), Option("KILL_PROCESS_TREE"), Option("STOP_SERVICE")]);

        Assert.Equal(["STOP_SERVICE", "COPY_COMMANDS"], cards.Select(c => c.Id));
        var copy = cards.Single(c => c.Id == "COPY_COMMANDS");
        Assert.Equal(["cmd-STOP_SERVICE"], copy.EquivalentCommands);
    }

    [Fact]
    public void Cards_have_no_copy_card_when_only_kill_options_exist() =>
        Assert.Empty(PortCheckViewModel.BuildCards([Option("KILL_PROCESS"), Option("KILL_PROCESS_TREE")]));

    [Fact]
    public void No_primary_card_when_the_port_is_free() =>
        Assert.Null(PortCheckViewModel.PickPrimary([Option("STOP_SERVICE")], PortVerdict.Free));

    [Fact]
    public void No_primary_card_for_an_unexplained_access_denied() =>
        Assert.Null(PortCheckViewModel.PickPrimary(
            [Option("RESTART_WINNAT"), Option("RELAUNCH_ELEVATED")], PortVerdict.BlockedPrivileged));

    [Fact]
    public void No_primary_card_when_only_url_acl_firewall_rule_and_copy_remain() =>
        Assert.Null(PortCheckViewModel.PickPrimary(
            [Option("DELETE_URLACL"), Option("ADD_FIREWALL_RULE"), Option("COPY_COMMANDS")], PortVerdict.OccupiedByProcess));

    [Fact]
    public void Stop_service_is_primary_next_to_url_acl()
    {
        var stop = Option("STOP_SERVICE");
        Assert.Equal(stop, PortCheckViewModel.PickPrimary(
            [Option("DELETE_URLACL"), stop, Option("COPY_COMMANDS")], PortVerdict.OccupiedByProcess));
    }

    [Fact]
    public void Row_without_a_listener_has_no_end_task_action()
    {
        var info = new ProcessInfo(1, "node", null, null, null, null, null, null, null, null, false, null, false, null, []);
        var row = new ProcessRowViewModel(info, new FakeLocalizer(), _ => Task.CompletedTask, null!, canKill: false);

        Assert.False(row.CanEndTask);
        Assert.False(row.ShowKillButtons);
        Assert.False(row.ShowKillInMenu);
        Assert.False(row.EndTaskCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("svchost", false, true, false)]
    [InlineData("node", false, false, true)]
    [InlineData("svchost", true, false, true)]
    public void Row_shows_kill_in_menu_only_for_warned_killable_processes(
        string name, bool isProtected, bool inMenu, bool buttons)
    {
        var info = new ProcessInfo(1, name, null, null, null, null, null, null, null, null, false, null, isProtected, null, []);
        var row = new ProcessRowViewModel(info, new FakeLocalizer(), _ => Task.CompletedTask, null!);

        Assert.Equal(inMenu, row.ShowKillInMenu);
        Assert.Equal(buttons, row.ShowKillButtons);
        Assert.False(row.HasExecutablePath);
        Assert.False(row.HasUserOrStartTime);
    }

    private sealed class FakeLocalizer : ILocalizer
    {
        public event PropertyChangedEventHandler? PropertyChanged { add { } remove { } }

        public AppLanguage Language { get; set; }

        public FlowDirection FlowDirection => FlowDirection.LeftToRight;

        public string this[string key] => key;

        public string Format(string key, params object[] args) => key;
    }
}
