using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Plugin.Ipc;
using TrouvailleXIV.Collectables;

// The vectors GatherBuddy declares its tooltip with: the gate is asked for with the very same type.
using GameVector2 = FFXIVClientStructs.FFXIV.Common.Math.Vector2;

namespace TrouvailleXIV;

/// <summary>
/// What GatherBuddy (https://github.com/Ottermandias/GatherBuddy) adds, while it is installed and
/// loaded. It sends the player to gather an item: it marks the nearest node or fishing hole on
/// the map, teleports to the nearest aetheryte and puts the gear of the class on. The plugin has
/// no window on one item, and no IPC that gathers: it is asked through its own commands, as the
/// player would type them. Through its IPC it says when an item can be gathered, and draws the
/// tooltip it has of a fish.
/// </summary>
internal static class GatherBuddy
{
    /// <summary>The name Dalamud knows the plugin by.</summary>
    private const string InternalName = "GatherBuddy";

    /// <summary>The name ImGui knows the window of the plugin by: the part of its title that does not change with its version.</summary>
    private const string WindowName = "###GatherBuddyMain";

    /// <summary>The name the plugin gives the tab bar of its window, and those of its tabs: they are not translated.</summary>
    private const string TabBarName = "ConfigTabs###GatherBuddyConfigTabs";
    private const string FishTab = "Fish";
    private const string GatherablesTab = "Gatherables";
    private const string LocationsTab = "Locations";

    /// <summary>How long a tab is still wanted after the window was asked for: the time for the plugin to draw it.</summary>
    private static readonly TimeSpan TabWantedFor = TimeSpan.FromSeconds(2);

    private static string? tabWanted;
    private static long tabWantedAt;

    /// <summary>How many items are asked of the plugin in one frame, at most: a whole collection is not asked at once.</summary>
    private const int AskedPerFrame = 100;

    /// <summary>
    /// How many windows are asked for: the column reads the first, the tooltip lists them all.
    /// With more than one, the plugin still has one to give when the first ends, while it works
    /// out the next.
    /// </summary>
    private const byte WindowsAsked = 4;

    /// <summary>How many times an item said always available is asked again soon after: see <see cref="Ask"/>.</summary>
    private const int SoonAskedAgain = 5;

    /// <summary>How long the list of plugins is trusted: it is not read for every row of every frame.</summary>
    private static readonly TimeSpan AvailableKept = TimeSpan.FromSeconds(1);

    /// <summary>How long the plugin is left alone after a call that failed.</summary>
    private static readonly TimeSpan Silence = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan AlwaysAskedSoon = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan AlwaysAskedLater = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan UnknownAskedAgain = TimeSpan.FromMinutes(10);

    private static readonly Dictionary<uint, Answer> Answers = [];
    private static ICallGateSubscriber<uint, byte, IEnumerable<(DateTimeOffset Start, TimeSpan Length)>>? queryUptimes;
    private static ICallGateSubscriber<uint, uint?, GameVector2, GameVector2, GameVector2, bool, object>? drawFishTooltip;
    private static long availableAskedAt;
    private static bool available;
    private static DateTimeOffset silentUntil;
    private static int frame;
    private static int askedThisFrame;

    /// <summary>
    /// When an item can be gathered next: from when, until when. The window may be open already.
    /// An item that can always be gathered has one that never ends.
    /// </summary>
    public readonly record struct Uptime(DateTimeOffset Start, DateTimeOffset End)
    {
        public bool Always => End == DateTimeOffset.MaxValue;

        public bool OpenAt(DateTimeOffset now) => Start <= now;
    }

    /// <summary>What the plugin last said of an item, and when it is asked again.</summary>
    private sealed class Answer
    {
        public Uptime? Window;

        /// <summary>Every window the plugin gave, the next first: <see cref="Window"/>, then the ones after it.</summary>
        public IReadOnlyList<Uptime> Windows = [];
        public DateTimeOffset AskAt;
        public int Asked;

        /// <summary>Whether the plugin ever gave a window that ends: the item is not one that can always be gathered.</summary>
        public bool Timed;
    }

    /// <summary>Whether the plugin is there to take the request: installed, and loaded.</summary>
    public static bool Available
    {
        get
        {
            if (availableAskedAt != 0 && Stopwatch.GetElapsedTime(availableAskedAt) < AvailableKept)
                return available;

            availableAskedAt = Stopwatch.GetTimestamp();
            available = Plugin.PluginInterface.InstalledPlugins.Any(plugin => plugin.IsLoaded && plugin.InternalName == InternalName);

            // What it said is not kept past it: it may come back with other data.
            if (!available && Answers.Count > 0)
            {
                Answers.Clear();
                Revision++;
            }

            return available;
        }
    }

    /// <summary>Goes up each time the plugin says something else of an item: what is sorted on the windows is sorted again.</summary>
    public static int Revision { get; private set; }

    /// <summary>Whether the plugin has a tab on what the collection holds: its header then opens the window of the plugin there.</summary>
    public static bool HasTab(CollectionKind kind)
        => kind is CollectionKind.FishGuide or CollectionKind.GatheringLog or CollectionKind.FishingLog;

    /// <summary>
    /// Whether the entry is an item to gather: one of the gathering log, or a fish of the guide.
    /// Those of the fishing log are holes and grounds, which GatherBuddy does not take.
    /// </summary>
    public static bool CanGather(Collectable entry)
        => entry.Kind is CollectionKind.GatheringLog or CollectionKind.FishGuide;

    /// <summary>Whether the plugin has a tooltip of the entry: it has one of a fish, none of an item of the gathering log.</summary>
    public static bool HasFishTooltip(Collectable entry)
        => entry.Kind == CollectionKind.FishGuide && entry.GatheredItemId != 0;

    /// <summary>
    /// Asks for the item of the entry. The commands take a name and no id: the entry is named
    /// as its item is, in the language of the client, which is the one GatherBuddy looks in
    /// first. False when the plugin did not take the command.
    /// </summary>
    public static bool Gather(Collectable entry)
        => Plugin.CommandManager.ProcessCommand($"{(entry.Kind == CollectionKind.FishGuide ? "/gatherfish" : "/gather")} {entry.Name}");

    /// <summary>
    /// Opens the window of the plugin, or brings it to the front when it is open already. Its
    /// command alone would close an open window: ImGui is asked first whether the window is
    /// drawn, under the name the plugin gives it. False when the plugin did not take the command.
    /// </summary>
    /// <remarks>
    /// The window opens on the tab of the plugin that lists what the collection holds: its fish
    /// for the fish guide, its gatherables for the gathering log, its locations, which are the
    /// fishing holes and the nodes, for the fishing log. The tab is picked by
    /// <see cref="SelectWantedTab"/>, at once or in a later frame, once the window is drawn.
    /// </remarks>
    public static unsafe bool Open(CollectionKind kind)
    {
        var tab = kind switch
        {
            CollectionKind.FishGuide => FishTab,
            CollectionKind.FishingLog => LocationsTab,
            _ => GatherablesTab,
        };
        (tabWanted, tabWantedAt) = (tab, Stopwatch.GetTimestamp());

        var window = ImGuiP.FindWindowByName(WindowName);
        if (window.Handle == null || !(window.Active || window.WasActive))
            return Plugin.CommandManager.ProcessCommand("/gatherbuddy");

        ImGui.SetWindowCollapsed(WindowName, false);
        ImGui.SetWindowFocus(WindowName);
        SelectWantedTab();
        return true;
    }

    /// <summary>
    /// Picks the tab <see cref="Open"/> asked for, once the window of the plugin is drawn: called
    /// every frame, it does nothing while no tab is wanted. The plugin has no command and no IPC
    /// that picks a tab: the tab bar is found in ImGui, under the ids the plugin gives it, and
    /// told which tab to select next. Given up after a moment, when the window never came or
    /// its tab bar is not the one expected: the window then stays on the tab it had.
    /// </summary>
    public static unsafe void SelectWantedTab()
    {
        if (tabWanted is not { } tab)
            return;

        if (Stopwatch.GetElapsedTime(tabWantedAt) > TabWantedFor)
        {
            tabWanted = null;
            return;
        }

        var window = ImGuiP.FindWindowByName(WindowName);
        if (window.Handle == null || !window.Active && !window.WasActive)
            return;

        // The bar is named in the window. The plugin pushes the name of a tab as an id before
        // the tab itself, inside the bar: the id of the tab is its name, twice over.
        var barId = ImGuiP.ImHashStr(TabBarName, window.ID);
        var bars = ImGui.GetCurrentContext().TabBars;
        var index = bars.Map.GetInt(barId, -1);
        if (index < 0 || index >= bars.Buf.Size)
            return;

        bars.Buf.Data[index].NextSelectedTabId = ImGuiP.ImHashStr(tab, ImGuiP.ImHashStr(tab, barId));
        tabWanted = null;
    }

    /// <summary>
    /// When the item can be gathered next, as the plugin last said, without asking it anything:
    /// what a sort reads, which must find the same answer all along. Null when nothing is known:
    /// the plugin is not loaded, does not know the item, was not asked yet, or the window it gave
    /// has ended since.
    /// </summary>
    public static Uptime? KnownUptime(uint itemId, DateTimeOffset now)
        => itemId != 0 && Answers.TryGetValue(itemId, out var answer) && answer.Window is { } window && window.End > now ? window : null;

    /// <summary>
    /// When the item can be gathered next. The plugin is asked when the item is new, or when what
    /// it said is to be asked again, a few items per frame at most: the others keep their last
    /// answer until a later frame.
    /// </summary>
    public static Uptime? UptimeOf(uint itemId, DateTimeOffset now)
    {
        if (itemId == 0 || !Available)
            return null;

        if (!Answers.TryGetValue(itemId, out var answer))
            Answers[itemId] = answer = new Answer();

        if (now >= answer.AskAt && now >= silentUntil)
        {
            var current = ImGui.GetFrameCount();
            if (current != frame)
                (frame, askedThisFrame) = (current, 0);

            if (askedThisFrame < AskedPerFrame)
            {
                askedThisFrame++;
                Ask(itemId, answer, now);
            }
        }

        return answer.Window is { } window && window.End > now ? window : null;
    }

    /// <summary>
    /// The next windows of the item, the soonest first, as the plugin last said, without asking
    /// it anything: up to four, fewer while the plugin works them out, one that never ends for an
    /// item that can always be gathered. Empty when nothing is known.
    /// </summary>
    public static IEnumerable<Uptime> KnownUptimes(uint itemId, DateTimeOffset now)
        => itemId != 0 && Available && Answers.TryGetValue(itemId, out var answer) ? answer.Windows.Where(window => window.End > now) : [];

    /// <summary>
    /// Draws the tooltip the plugin has of a fish: when it is up, its weather, its bait and the
    /// fish it is mooched from, its fishing holes. False, with nothing drawn, when the plugin is
    /// not loaded or its last call failed.
    /// </summary>
    public static bool DrawFishTooltip(uint itemId)
    {
        if (itemId == 0 || !Available || DateTimeOffset.UtcNow < silentUntil)
            return false;

        // The sizes the plugin gives its own windows. No zone: the bait is not narrowed to one.
        var icon = Size(40);
        var weatherIcon = Size(30);
        var smallIcon = Size(20);
        ImGui.BeginTooltip();
        try
        {
            drawFishTooltip ??= Plugin.PluginInterface.GetIpcSubscriber<uint, uint?, GameVector2, GameVector2, GameVector2, bool, object>("GatherBuddy.DrawFishToolitp");
            drawFishTooltip.InvokeAction(itemId, null, icon, smallIcon, weatherIcon, true);
            return true;
        }
        catch (Exception)
        {
            // The plugin is not ready, or its gate is not the one expected: no tooltip for a while.
            silentUntil = DateTimeOffset.UtcNow + Silence;
            return false;
        }
        finally
        {
            ImGui.EndTooltip();
        }
    }

    private static GameVector2 Size(float side)
    {
        var scaled = ImGuiHelpers.ScaledVector2(side, side);
        return new GameVector2(scaled.X, scaled.Y);
    }

    /// <summary>
    /// Asks the plugin for the next window of the item. It answers nothing of an item it does not
    /// know, and a window that never ends of one that can always be gathered. It says the same of
    /// a timed item whose windows it has not worked out yet, which it does in the background once
    /// asked: an item said always available is asked again, soon a few times, then now and then.
    /// </summary>
    private static void Ask(uint itemId, Answer answer, DateTimeOffset now)
    {
        var windows = new List<Uptime>();
        try
        {
            queryUptimes ??= Plugin.PluginInterface.GetIpcSubscriber<uint, byte, IEnumerable<(DateTimeOffset Start, TimeSpan Length)>>("GatherBuddy.QueryUptimes");
            foreach (var (start, length) in queryUptimes.InvokeFunc(itemId, WindowsAsked))
            {
                var end = length == TimeSpan.MaxValue || length >= DateTimeOffset.MaxValue - start ? DateTimeOffset.MaxValue : start + length;
                if (end <= now)
                    continue;

                windows.Add(new Uptime(start, end));
            }
        }
        catch (Exception)
        {
            // The plugin is not ready, or answers something else than expected: it is left alone
            // for a while, and what it said before stands.
            silentUntil = now + Silence;
            return;
        }

        Uptime? window = windows.Count > 0 ? windows[0] : null;
        answer.Asked++;
        answer.Timed |= window is { Always: false };
        if (answer.Timed && window is { Always: true })
        {
            // A timed item said always available: the plugin is working its next window out.
            window = null;
            windows.Clear();
            answer.AskAt = now + AlwaysAskedSoon;
        }
        else
        {
            // The plugin works the windows out one after the other: while it gave fewer than
            // asked, it is asked again before the first ends, for the tooltip to have them all.
            var again = now + (answer.Asked <= SoonAskedAgain ? AlwaysAskedSoon : AlwaysAskedLater);
            answer.AskAt = window switch
            {
                null => now + UnknownAskedAgain,
                { Always: true } => again,
                { } timed => windows.Count < WindowsAsked && again < timed.End ? again : timed.End,
            };
        }

        answer.Windows = windows;

        if (answer.Window != window)
        {
            answer.Window = window;
            Revision++;
        }
    }
}
