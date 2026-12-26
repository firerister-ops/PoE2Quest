using POE2Radar.Overlay;
using POE2Radar.Overlay.Native;
using POE2Radar.Core.Game;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vec = System.Numerics.Vector2;

internal static class QuestWindowChecks
{
    private sealed class TestSession : IQuestSession
    {
        public QuestSettings Settings { get; set; } = new();
        public Action<QuestView>? Publish;
        public Action? ToggleRoute, ToggleFlasks;
        public bool Fail;
        public QuestClient[] Available = [];
        public QuestClient? LastClient;
        public QuestClient[] Clients() => Available;
        public void Run(QuestClient client, CancellationToken stop, Action<QuestView> update, Action toggleRoute, Action toggleFlasks)
        {
            LastClient = client;
            if (client != QuestClient.Automatic)
                client.VerifyStart(Available.FirstOrDefault(c => c.Pid == client.Pid)?.Started);
            if (Fail) throw new InvalidOperationException("Игра Path of Exile 2 не найдена.");
            ToggleRoute = toggleRoute;
            ToggleFlasks = toggleFlasks;
            Publish = update;
            update(new("Тестовый герой", "Cemetery of the Eternals", "Asinia"));
            stop.WaitHandle.WaitOne();
        }
    }

    private static void Check(bool success, string label)
    {
        if (!success) throw new Exception(label);
        Console.WriteLine("OK " + label);
    }

    private static void FlaskChecks()
    {
        var taps = new List<ushort>();
        var service = new AutoFlask(key => { taps.Add(key); return true; });
        Check(System.Text.Json.JsonSerializer.Deserialize<QuestSettings>(
            """{"quests":true,"route":false,"tiles":true,"reveal":true}""") == new QuestSettings(Route: false),
            "flasks: upgrading an old config keeps the line setting and leaves flasks disabled");
        var enabled = new QuestSettings(Flasks: true);
        var low = new Poe2Live.Vitals(64,100,29,100,0,0);
        service.Tick(new(),low,true,0);
        service.Tick(enabled,low,false,0);
        service.Tick(enabled,null,true,0);
        service.Tick(enabled,low with { HpCur = 0 },true,0);
        service.Tick(enabled,low with { HpCur = 65, ManaCur = 30 },true,0);
        Check(taps.Count == 0,"flasks: disabled, background, missing, dead and equal thresholds stay idle");
        service.Tick(enabled,low,true,0);
        service.Tick(enabled,low,true,1999);
        Check(taps.SequenceEqual(new ushort[]{'1','2'}),"flasks: both low, cooldown blocks repeats");
        service.Tick(enabled,low,true,2000);
        service.Tick(enabled,low,true,2500);
        Check(taps.SequenceEqual(new ushort[]{'1','2','2','1'}),"flasks: independent cooldowns");
        taps.Clear();
        var shield = enabled with { Mode = "EnergyShield", LifeKey = 'Q', ManaPct = 0 };
        service.Tick(shield,low,true,5000);
        Check(taps.Count == 0,"flasks: absent shield ignored");
        var hurt = low with { HpCur = 98, EsCur = 49, EsUnreserved = 100 };
        service.Tick(shield,hurt,true,5000);
        service.Tick(shield with { Mode = "Either" },hurt,true,7500);
        service.Tick(shield with { Mode = "Either" },low,true,10000);
        Check(taps.SequenceEqual(new ushort[]{'Q','Q','Q'}),"flasks: ES, either and custom key");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        var temp = Directory.CreateTempSubdirectory("quest-ui-");
        try
        {
            if (args is ["--replay", ..])
            {
                if (args.Length != 3) throw new ArgumentException("Expected --replay <telemetry-root-or-run> <report.csv>");
                using var output = new StreamWriter(args[2]);
                new CampaignReplay(output, temp.FullName).Run(CampaignReplay.Runs(args[1]));
                return 0;
            }
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Startup += async (_, _) =>
            {
                try { await Run(temp.FullName, args.FirstOrDefault()); app.Shutdown(0); }
                catch (Exception ex) { Console.Error.WriteLine(ex); app.Shutdown(1); }
            };
            return app.Run();
        }
        finally { temp.Delete(true); }
    }

    private static async Task Run(string directory, string? output)
    {
        var diagnostic = new QuestDiagnostics(directory);
        Check(QuestIcons.Resolve("tattooHandIn",null)==QuestIcon.Talk &&
            QuestIcons.Resolve("totems/23/0",null)==QuestIcon.Totem,"totem trial and exchange icons");
        Check(Enumerable.Range(1,3).All(i => QuestIcons.Resolve("pickup/BlankTattoo"+i,null)==QuestIcon.Item)
            && QuestIcons.Resolve("pickup/BlankTattoo4",null)==QuestIcon.Coin, "trial tattoos and silver coin use distinct icons");
        Check(QuestIcons.Resolve("pastDoryani","Дориани → портал времени") == QuestIcon.Talk &&
            QuestIcons.Resolve("navali",null) == QuestIcon.Quest &&
            QuestIcons.Resolve("navaliTrial",null) == QuestIcon.Talk &&
            QuestIcons.Resolve("caravanMap",null) == QuestIcon.Map &&
            QuestIcons.Resolve("local/bust/23",null) == QuestIcon.Checkpoint, "dynamic travel action icons");
        Check(QuestIcons.Resolve("freeCedrus",null)==QuestIcon.Rescue &&
            QuestIcons.Resolve("talkCedrus",null)==QuestIcon.Talk &&
            QuestIcons.Resolve("fightOdyg",null)==QuestIcon.Boss &&
            QuestIcons.Resolve("reachHideaway",null)==QuestIcon.Boss &&
            QuestIcons.Resolve("afterOdyg",null)==QuestIcon.Exit &&
            QuestIcons.Resolve("enterHideaway",null)==QuestIcon.Exit, "Oriath Harbour rescue, talk, boss and entry icons");
        foreach (var mentorKey in new[] { "afterJamanra", "caravanShrine", "caravanMentor", "islandTalk",
            "excavatedSite", "finalMentor", "cradleMentor", "introMentor", "dreamMentor" })
            Check(QuestIcons.Resolve(mentorKey, null) == QuestIcon.Talk, "Hooded One dialogue " + mentorKey);
        Check(QuestIcons.Resolve("fight/benedictus", null) == QuestIcon.Boss &&
            QuestIcons.Resolve("excavatedSite", "Пройдите по мосту в дальнюю комнату") == QuestIcon.Talk &&
            QuestIcons.Resolve(null, "Скрытный") == QuestIcon.Talk &&
            QuestIcons.Resolve(null, "The Hooded One") == QuestIcon.Talk &&
            QuestIcons.Resolve("leaveSite", "Вернитесь в Кингсмарш") == QuestIcon.Exit,
            "Digsite icons: Benedictus, bridge to the Hooded One, return to Kingsmarch");
        var arena = new Poe2Live.Landmark("PrisonerArena01","arena",new(2645,2001),169)
            { Footprint = new(2507,1863,299,299) };
        var prisonerGoal = new Objective("t:arena",arena.Name,arena.Center,arena);
        var prisonDoor = new Poe2Live.EntityDot { Id=12, Grid=new(2656.5f,1853.5f), Metadata="Objects/PrisonBossDoor" };
        var middleDoor = prisonDoor with { Id=11, Grid=new(2656.5f,1724.5f) };
        var outerDoor = prisonDoor with { Id=10, Grid=new(2656.5f,1596) };
        Poe2Live.EntityDot[] doors = [prisonDoor, outerDoor, middleDoor];
        Check(QuestSession.PrisonApproach(prisonerGoal,new(2656,1500),doors).Grid == outerDoor.Grid &&
            QuestSession.PrisonApproach(prisonerGoal,new(2667,1709),doors).Grid == middleDoor.Grid &&
            QuestSession.PrisonApproach(prisonerGoal,new(2656,1789),doors).Grid == prisonDoor.Grid &&
            QuestSession.PrisonApproach(prisonerGoal,new(2658,1859),doors) == prisonerGoal, "three prison doors delivered out of order");
        var hall = new Poe2Live.TerrainData([1,1,0,1,1,0,1,1,0,1],10,1);
        var paths = new POE2Radar.Core.Pathfinding.PathPlanner();
        Check(paths.Plan(hall,(0,0),(9,0)).Count == 0 &&
            paths.Plan(hall,(0,0),(9,0),allowPartial:true)[^1] == (1,0) &&
            paths.Plan(hall,(3,0),(9,0),allowPartial:true)[^1] == (4,0) &&
            paths.Plan(hall,(6,0),(9,0),allowPartial:true)[^1] == (7,0), "unloaded prison gates stop path on near side");
        Check(QuestSession.PrisonApproach(prisonerGoal,new(284,537),[prisonDoor]).Grid == prisonDoor.Grid &&
            QuestSession.PrisonApproach(prisonerGoal,new(2656,1910),[prisonDoor]) == prisonerGoal &&
            QuestSession.PrisonApproach(prisonerGoal,new(284,537),[]) == prisonerGoal, "route to prison door until inside");
        Check(QuestIcons.Resolve(null,"Armoury") == QuestIcon.Chest &&
            QuestIcons.Resolve(null,"Dungeon entrance down") == QuestIcon.Down &&
            QuestIcons.Resolve("prison",null) == QuestIcon.Down &&
            QuestIcons.Resolve("justice",null) == QuestIcon.Altar &&
            QuestIcons.Resolve("heart",null) == QuestIcon.Exit &&
            QuestIcons.Resolve("pickup/SacrificialHeart",null) == QuestIcon.Heart &&
            QuestIcons.Resolve(null,"unclassified") == QuestIcon.Quest, "prison, heart and fallback icons");
        Check(QuestUpdater.IsUpgrade("0.1.0-beta.9","0.1.0-beta.10") &&
            !QuestUpdater.IsUpgrade("0.1.0-beta.10","0.1.0-beta.9") &&
            QuestUpdater.IsUpgrade("0.1.0-beta.3.dev.1","0.1.0-beta.3") &&
            !QuestUpdater.IsUpgrade("0.1.0","0.1.0") &&
            QuestUpdater.IsUpgrade("0.1.0","0.1.0-beta.3"), "channel changes and numeric update order");
        try {
            new ReleaseInfo("Beta","0.1.0-beta.3","x","y",Convert.ToBase64String(new byte[64])).Verify("Beta");
            Check(false,"invalid update signature accepted");
        } catch (InvalidDataException) { Check(true,"reject unsigned update"); }
        try {
            ReleaseInfo.VerifyFile(typeof(QuestWindowChecks).Assembly.Location,"00");
            Check(false,"invalid SHA accepted");
        } catch (InvalidDataException) { Check(true,"reject damaged package"); }
        diagnostic.Start();
        diagnostic.Enter("G5_7");
        diagnostic.Goal("phanos");
        diagnostic.Goal("phanos");
        diagnostic.Enter("G5_8_1");
        diagnostic.Error("load", new IOException("private-character-name"));
        diagnostic.Stop();
        var report = File.ReadAllText(Path.Combine(directory, "quest-summary.json"));
        using var json = System.Text.Json.JsonDocument.Parse(report);
        var summary = json.RootElement;
        Check(summary.GetProperty("visits").GetInt32() == 2 && summary.GetProperty("goalChanges").GetInt32() == 1
              && summary.GetProperty("events").GetArrayLength() == 6, "quest summary tracks transitions, deduplicates goals");
        Check(summary.GetProperty("errors").GetInt32() == 1 && report.Contains("IOException") &&
              !report.Contains("private-character-name"), "diagnostic error excludes private exception text");

        var session = new QuestDiagnostics(directory);
        session.Start(43210);
        session.Attached(43210);
        session.Enter("G1_1");
        session.Goal("river");
        var sampleGoal = new Objective("private-handle", "private-label", new Vec(51, 42));
        session.Route("planning", "background", sampleGoal);
        session.Route("ready", "world", sampleGoal, 4, 3, 1.25);
        session.Route("ready", "world", sampleGoal, 4, 3, 1.25);
        session.Route("ready", "background", sampleGoal, 4, 0, 1.25);
        session.Route("no-path", "world", sampleGoal, reason: "blocked-goal-window");
        session.Route("hint-only", "world", portal: "caption");
        session.Route("hint-only", "world", portal: "caption");
        session.Route("hint-only", "world", portal: "button");
        CampaignSearchArea[] search = [new(new(388,917),188,"private-label")];
        session.Route("hint-only","map", searches: search);
        session.Route("hint-only","map", searches: search);
        session.Route("hint-only","map");
        session.Error("planner", new IOException("private-message"));
        session.Stop();
        var logs = Directory.GetFiles(Path.Combine(directory, "logs"), "*.jsonl");
        Check(logs.Length == 2, "one local log per Start, including automatic PID");
        var lines = logs.Select(File.ReadAllLines).Single(rows => rows.Any(row => row.Contains("43210")));
        var entries = lines.Select(line => System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(line)).ToArray();
        var records = entries.Where(e => e.GetProperty("event").GetString() == "route")
            .Select(e => e.GetProperty("route")).ToArray();
        Check(entries[0].GetProperty("event").GetString() == "start" &&
            entries[^1].GetProperty("event").GetString() == "stop" &&
            entries.All(e => e.GetProperty("pid").GetInt32() == 43210) &&
            entries[4].GetProperty("area").GetString() == "G1_1" &&
            entries[4].GetProperty("goal").GetString() == "river", "session identity and route context");
        Check(records.Length == 8 && records[6].GetProperty("searchAreas")[0].GetProperty("x").GetSingle() == 388 &&
            records[7].GetProperty("searchAreas").ValueKind == System.Text.Json.JsonValueKind.Null,
            "III record displayed search circles and clearing without duplicate frames");
        Check(records.Length == 8 && records[4].GetProperty("portal").GetString() == "caption" &&
            records[5].GetProperty("portal").GetString() == "button", "portal: log presentation changes only");
        Check(records.Length == 8 && records[1].GetProperty("segments").GetInt32() == 3 &&
            records[1].GetProperty("endGap").GetDouble() == 1.25 &&
            records[2].GetProperty("view").GetString() == "background" &&
            records[3].GetProperty("state").GetString() == "no-path" &&
            records[3].GetProperty("reason").GetString() == "blocked-goal-window", "deduplicate frames and keep interruptions");
        Check(!logs.Any(f => File.ReadAllText(f).Contains("private-")) &&
            entries[^2].GetProperty("error").GetString()!.Contains("planner/IOException"),
            "session logs omit private handles, names, labels and exception messages");
        var summaryOnly = File.ReadAllText(Path.Combine(directory, "quest-summary.json"));
        Check(!summaryOnly.Contains("\"pid\"") && !summaryOnly.Contains("\"route\""), "manual summary excludes session details");

        var fake = new TestSession();
        var window = new QuestWindow(directory, fake) { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        T Control<T>(string name) where T : FrameworkElement => (T)window.FindName(name);
        void Shot(string name)
        {
            window.UpdateLayout();
            Check(window.ActualWidth == 350 && window.ActualHeight <= 540, "fits 800x600 and 1600x900: " + name);
            if (output == null) return;
            Directory.CreateDirectory(output);
            var shot = new RenderTargetBitmap(350,(int)Math.Ceiling(window.ActualHeight),96,96,PixelFormats.Pbgra32);
            shot.Render(window);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(shot));
            using var stream = File.Create(Path.Combine(output,name+".png"));
            png.Save(stream);
        }
        static async Task Until(Func<bool> done)
        {
            using var timeout = new CancellationTokenSource(4000);
            while (!done()) await Task.Delay(20, timeout.Token);
        }
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(fake.Settings.Language == "en" && Control<Button>("Start").Content.ToString() == "Start",
            "English is the default interface language");
        Shot("idle");
        var language = Control<ComboBox>("InterfaceLanguage");
        language.SelectedItem = language.Items.OfType<Choice>().Single(x => x.Id == "ru");
        var options = Control<Expander>("FlaskOptions");
        Check(!options.IsExpanded && !fake.Settings.Flasks && fake.Settings.LifeKey == '1' &&
            fake.Settings.ManaKey == '2', "flasks: disabled and collapsed by default");
        options.IsExpanded = true;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Shot("flasks");
        Check(Control<ComboBox>("Mode").SelectedIndex == 0 && Control<TextBox>("LifePct").Text == "65"
            && Control<TextBox>("ShieldPct").Text == "50" && Control<TextBox>("ManaPct").Text == "30",
            "flasks: original thresholds");
        options.IsExpanded = false;
        var firstClient = new QuestClient(12840, "PathOfExile", DateTime.UnixEpoch);
        var secondClient = new QuestClient(55214, "PathOfExileSteam", DateTime.UnixEpoch);
        var clients = Control<ComboBox>("Client");
        clients.IsDropDownOpen = true;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(clients.Items.Count == 1 && clients.SelectedItem as QuestClient == QuestClient.Automatic,
            "no game keeps automatic mode available");
        clients.IsDropDownOpen = false;
        fake.Available = [firstClient, secondClient];
        clients.IsDropDownOpen = true;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(clients.Items.Count == 3 && ((FrameworkElement)clients.ItemContainerGenerator.ContainerFromIndex(2)).IsVisible &&
            ((QuestClient)clients.Items[2]).Label == "PID 55214 · PathOfExileSteam", "client list refreshes when opened");
        clients.SelectedIndex = 2;
        clients.IsDropDownOpen = false;
        var flags = new[] { "Quests", "Route", "Tiles", "Reveal" };
        Check(flags.All(n => Control<CheckBox>(n).IsChecked == true), "all four settings on by default");
        void Toggle(string name) => ((IToggleProvider)new CheckBoxAutomationPeer(Control<CheckBox>(name))).Toggle();
        foreach (var name in flags) Toggle(name);
        Check(fake.Settings == new QuestSettings(false,false,false,false,Language: "ru"), "toggles apply without a game");
        Check(Control<ComboBox>("Navigation").SelectedIndex == 0 && Control<Slider>("RouteLineSize").Value == 100 &&
            Control<Slider>("RouteCompassSize").Value == 100 && Control<Slider>("RouteIconSize").Value == 100,
            "navigation defaults to compass at 100 percent");
        Control<ComboBox>("Navigation").SelectedIndex = 2;
        Control<Slider>("RouteLineSize").Value = 120;
        Control<Slider>("RouteCompassSize").Value = 85;
        Control<Slider>("RouteIconSize").Value = 145;
        Check(fake.Settings.Navigation == NavigationMode.Trail && fake.Settings.LineSize == 120 &&
            fake.Settings.CompassSize == 85 && fake.Settings.IconSize == 145,
            "trail and size apply to running settings");
        window.Close();
        window = new QuestWindow(directory, fake) { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        Check(flags.All(n => Control<CheckBox>(n).IsChecked == false), "all four settings survive restart");
        Check(Control<ComboBox>("Navigation").SelectedIndex == 2 && Control<Slider>("RouteLineSize").Value == 120 &&
            Control<Slider>("RouteCompassSize").Value == 85 && Control<Slider>("RouteIconSize").Value == 145,
            "navigation mode and size survive restart");
        Toggle("Route");
        Toggle("Quests");
        Toggle("Reveal");
        clients = Control<ComboBox>("Client");
        Check(clients.SelectedItem as QuestClient == QuestClient.Automatic, "a panel restart never restores a PID");
        var start = Control<Button>("Start");
        void Click() => ((IInvokeProvider)new ButtonAutomationPeer(start)).Invoke();
        fake.Fail = true;
        Click();
        await Until(() => Control<TextBlock>("Error").IsVisible);
        Shot("unavailable");
        Check(start.Content.ToString() == "Старт" && Control<TextBlock>("Error").Text.Contains("не найдена"), "failed start displays the session error");
        Check(fake.LastClient == QuestClient.Automatic && clients.IsEnabled, "automatic failed start unlocks client selection");
        fake.Fail = false;
        clients.IsDropDownOpen = true;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        clients.SelectedIndex = 2;
        clients.IsDropDownOpen = false;
        Click();
        await Until(() => Control<TextBlock>("Objective").Text == "Asinia");
        Check(window.FindName("Target") == null, "automatic objectives have no manual dropdown");
        var languages = Control<ComboBox>("InterfaceLanguage");
        Check(languages.Items.Count == 10 && QuestText.Languages.All(locale =>
            locale.Code == "ru" || QuestText.Text("Путевая точка", locale.Code) != "Путевая точка"),
            "all offered languages localize campaign instructions");
        languages.SelectedItem = languages.Items.OfType<Choice>().Single(x => x.Id == "en");
        Check(fake.Settings.Language == "en" && start.Content.ToString() == "Stop" &&
            QuestText.Text("Клиент PID 23388 закрыт. Выберите другой клиент.", "en") ==
                "Game client 23388 has closed. Select another client.",
            "switching the overlay language keeps variables and changes running controls");
        languages.SelectedItem = languages.Items.OfType<Choice>().Single(x => x.Id == "ru");
        Check(start.Content.ToString() == "Стоп" && Control<TextBlock>("Objective").Text == "Asinia", "connected quest view");
        Check(fake.LastClient == secondClient && !clients.IsEnabled, "start binds only the selected PID until stop");
        var key = new RouteHotkey();
        Check(!key.Pressed(false, true) && !key.Pressed(true, true) && !key.Pressed(true, false),
            "hotkey: ignore background and a key held on focus");
        Check(key.Pressed(true, true) && !key.Pressed(true, true) && !key.Pressed(true, false)
            && key.Pressed(true, true), "hotkey: one toggle per press");
        fake.ToggleFlasks!();
        await Until(() => fake.Settings.Flasks);
        Check(Control<CheckBox>("Flasks").IsChecked == true, "flasks: F8 updates toggle");
        fake.ToggleFlasks();
        await Until(() => !fake.Settings.Flasks);
        var original = fake.Settings;
        fake.ToggleRoute!();
        await Until(() => !fake.Settings.Route);
        var savedSettings = System.Text.Json.JsonSerializer.Deserialize<QuestSettings>(
            File.ReadAllText(Path.Combine(directory, "quest_settings.json")));
        Check(Control<CheckBox>("Route").IsChecked == false && savedSettings == original with { Route = false },
            "hotkey: only the route checkbox and its saved setting change");
        fake.ToggleRoute();
        await Until(() => fake.Settings.Route);
        Check(fake.Settings == original && Control<CheckBox>("Route").IsChecked == true,
            "hotkey: second press restores the line");
        fake.Publish!(new("Тестовый герой", "Cemetery of the Eternals", "Mausoleum"));
        await Until(() => Control<TextBlock>("Objective").Text == "Mausoleum");
        Shot("active");
        fake.Publish!(new("Тестовый герой", "The Grelwood", "The Red Vale"));
        await Until(() => Control<TextBlock>("Objective").Text == QuestText.Text("The Red Vale", "ru"));
        Click();
        await Until(() => start.Content.ToString() == "Старт");
        Check(Control<TextBlock>("Character").Text == "—", "stop clears session");
        Check(clients.IsEnabled && clients.SelectedItem as QuestClient == secondClient, "stop retains client selection");
        fake.ToggleRoute();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(fake.Settings == original, "hotkey: stopped session cannot toggle the route");
        fake.Available = [firstClient];
        Click();
        await Until(() => Control<TextBlock>("Error").IsVisible);
        Check(fake.LastClient == secondClient && clients.IsEnabled && Control<TextBlock>("Error").Text.Contains("55214"),
            "missing PID does not start the remaining game");
        fake.Available = [firstClient, secondClient with { Started = DateTime.UnixEpoch.AddDays(1) }];
        Click();
        await Until(() => Control<TextBlock>("Error").IsVisible);
        Check(fake.LastClient == secondClient && clients.IsEnabled && Control<TextBlock>("Error").Text.Contains("55214"),
            "exited client cannot fall back to another client or a reused PID");
        clients.IsDropDownOpen = true;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check(clients.SelectedIndex == -1, "refresh removes the closed selection without selecting a neighbor");
        clients.SelectedIndex = 1;
        clients.IsDropDownOpen = false;
        Click();
        await Until(() => Control<TextBlock>("Objective").Text == "Asinia");
        window.Close();
        await Until(() => !window.IsVisible);
        Check(true, "closing cancels active session");

        var saved = new QuestWindow(directory, fake);
        bool activated = false;
        saved.Activated += (_, _) => activated = true;
        saved.RestoreMinimized(secondClient.Pid);
        saved.Show();
        await Until(() => saved.Objective.Text == "Asinia");
        Check(!saved.Client.IsEnabled && saved.Start.Content.ToString() == "Стоп" &&
            fake.LastClient?.Pid == secondClient.Pid, "restart: resume the same PID without invoking a UI button");
        var handle = new System.Windows.Interop.WindowInteropHelper(saved).Handle;
        uint Styles() => (uint)OverlayNative.GetWindowLongPtrW(handle, OverlayNative.GWL_EXSTYLE);
        Check(!activated && !OverlayNative.IsForeground(handle) && (Styles() & OverlayNative.WS_EX_NOACTIVATE) != 0,
            "restart: showing minimized panel never activates it");
        Check(!saved.ShowActivated && saved.WindowState == WindowState.Minimized &&
            (saved.Client.SelectedItem as QuestClient)?.Pid == secondClient.Pid,
            "restart: retain selected PID without activation");
        saved.WindowState = WindowState.Normal;
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        Check((Styles() & OverlayNative.WS_EX_NOACTIVATE) == 0,
            "restart: user restore re-enables activation");
        saved.Mode.SelectedIndex = 2;
        saved.LifeKey.Text = "Q";
        saved.ManaKey.Text = "E";
        saved.LifeMs.Text = "1234";
        saved.ManaMs.Text = "999";
        saved.ShieldPct.Text = "44";
        saved.Flasks.IsChecked = true;
        saved.Close();
        await Until(() => !saved.IsVisible);
        var reopened = new QuestWindow(directory, fake);
        Check(fake.Settings is { Flasks: true, Mode: "Either", LifeMs: 1234, ManaMs: 999,
            ShieldPct: 44, LifeKey: 81, ManaKey: 69 }, "flasks: edited settings survive restart");
        reopened.Close();
        FlaskChecks();

        var tile = new Poe2Live.Landmark("Arena","Area/Arena.tdt",new Vec(52,42),1,"Arena");
        var objective = QuestSession.Resolve("t:"+tile.Key, [tile], []);
        Check(objective?.Grid == tile.Center && QuestSession.Resolve("t:stale",[tile],[]) is null, "zone-local landmark identity");
        var lighthouse = new Poe2Live.Landmark("TwilightLighthouse","TwilightLighthouse.tdt",new(1500,1600),25,"Bell - Currency")
            { Footprint = new(1449,1541,138,138) };
        var forgeRoom = new Poe2Live.Landmark("BossArena_Forge_PCR_01","forge.tdt",new(1575.5f,2507),540,"Boss")
            { Footprint = new(1173,2346,828,345) };
        var fightRoom = QuestSession.DigsiteArena([forgeRoom],null,new(720,410))[0];
        Check(fightRoom.Center==new Vec(1320,2518.5f) && fightRoom.ForgeRoom==new Vec(1863,2518.5f) &&
            QuestSession.Resolve("t:"+fightRoom.Key,[fightRoom],[])?.Grid==fightRoom.Center,
            "Digsite: recorded arena between entrance and forge door");
        foreach (bool vertical in new[]{true,false})
        foreach (bool reverse in new[]{true,false})
        {
            int w = vertical ? 345 : 828, h = vertical ? 828 : 345;
            var mask = new Poe2Live.TerrainData(new byte[(w+2)*(h+2)],w+2,h+2);
            for(int i=0;i<2;++i)
            {
                int along = reverse ? 829-i : i;
                mask.Walkable[vertical ? along*mask.Width+173 : 173*mask.Width+along]=1;
            }
            var rotated = forgeRoom with {Footprint=new(1,1,w,h)};
            var approach = QuestSession.DigsiteArena([rotated],mask,reverse ? new(2,2) : new(w,h))[0];
            Check((vertical ? approach.Center.Y : approach.Center.X)==(reverse ? 682 : 148) &&
                approach.ForgeRoom is { } farRoom && (vertical ? farRoom.Y : farRoom.X)==(reverse ? 139 : 691),
                $"Digsite: connected entrance wins over player side {vertical} {reverse}");
        }
        var bridgeMask = new Poe2Live.TerrainData(new byte[128*25],128,25);
        Array.Fill(bridgeMask.Walkable,(byte)1,12*128+99,28);
        for(int n=1;n<=3;n++)
        {
            Array.Fill(bridgeMask.Walkable,(byte)1,12*128,33*n);
            var end = QuestSession.BridgeEnd(bridgeMask,new(1,12),new(120,12),new(2,12));
            Check(n==3 ? end==null : end==new Vec(n*33-1,12),"Digsite bridge segment "+n);
        }
        var rewardsBell = new Poe2Live.Landmark("bell_feature_01","bell_feature_01.tdt",new(850,1550),9,"Bell (Rewards)");
        Poe2Live.Landmark[] bells = [rewardsBell,lighthouse];
        var currency = new LighthouseBell();
        currency.Reset("G4_8b",bells);
        var bellId = "t:" + lighthouse.Key;
        const string bellPath = "Metadata/Terrain/Gallows/Act4/4_8b/Objects/Bell";
        var regal = new Poe2Live.EntityDot(51,0,new(862,1552),default,default,bellPath+"Regal",0,0,true,0,default,false);
        var exalted = regal with { Id=52, Grid=new(1541,1610), Metadata=bellPath+"Exalted" };
        Check(!currency.NeedsScan(false, 0) && currency.NeedsScan(true, 0) &&
            ReferenceEquals(currency.Refine(bells,[regal]),bells) &&
            !currency.NeedsScan(true, 499) && currency.NeedsScan(true, 500), "currency bell ignores other rewards");
        var corrected = currency.Refine(bells,[regal,exalted]);
        var selectedBell = QuestSession.Resolve(bellId,bells,[]);
        Check(corrected[0]==rewardsBell && corrected[1].Center==exalted.Grid && bells[1]==lighthouse &&
            currency.Refine(selectedBell)?.Grid==exalted.Grid && !currency.NeedsScan(true, 1500),
            "currency bell marker and manual endpoint use the same observed position");
        currency.Reset("G4_8b",bells);
        Check(currency.Refine(selectedBell)?.Grid==lighthouse.Center,"currency bell coordinates reset between visits");
        using var route = new QuestRoute();
        var grid = new Poe2Live.TerrainData(Enumerable.Repeat((byte)1,64*64).ToArray(),64,64);
        PlannerRegressionChecks.Run(Check);
        await CheckpointChecks.Run(directory, Check);
        RiverbankChecks.Run(Check, directory);
        ReplayChecks.Run(directory, Check);
        var player = new Vec(8,9);
        Check(route.Advance(player, objective, null).Count == 0 && route.State == "terrain-unavailable",
            "distinguish missing terrain");
        await Until(() => route.Advance(player,objective,grid).Count > 0);
        Check(route.State == "ready" && route.EndGap == 0, "route result includes exact endpoint");
        var excavationTile = new Poe2Live.Landmark("TwilightExit_03","TwilightExit_03.tdt",new(150,10),30);
        var excavationGoal = QuestSession.Resolve("t:"+excavationTile.Key,[excavationTile],[]);
        var cliff = new Poe2Live.TerrainData(new byte[180*24],180,24);
        for(int y=0;y<24;y++) Array.Fill(cliff.Walkable,(byte)1,y*180,100);
        route.BeginVisit();
        await Until(() => route.Advance(player,excavationGoal,cliff).Count>0);
        Check(route.State=="ready" && route.EndGap>=51,"excavation: walk to accessible edge of blocked goal window");
        route.BeginVisit();
        var digGate = new Objective("e:72","Раскопки",new(90,10));
        await Until(() => route.Advance(player,digGate,cliff).Count>0);
        Check(route.EndGap==0,"excavation: switch from approach to exact gate");
        var estates = new Poe2Live.Landmark("EstatesEntrance_01","EstatesEntrance_01.tdt",new(150,10),20)
            { Footprint = new(99,0,102,24) };
        route.BeginVisit();
        var estatesGoal = QuestSession.Resolve("t:"+estates.Key,[estates],[]);
        await Until(() => route.Advance(player,estatesGoal,cliff).Count>0);
        Check(route.EndGap==51,"tile approach: reachable point beyond the old window");
        var island = new Poe2Live.TerrainData((byte[])cliff.Walkable.Clone(),180,24);
        island.Walkable[10*180+150]=1;
        route.BeginVisit();
        await Until(() => route.Advance(player,estatesGoal,island).Count>0);
        Check(route.EndGap==51,"tile approach: ignore disconnected centre and stay on reachable side");
        route.Reset();
        var blocked = new Poe2Live.TerrainData(new byte[64*64], 64, 64);
        await Until(() => { route.Advance(player, objective, blocked); return route.State == "no-path"; });
        Check(route.EndGap == null && route.NoPathReason == "blocked-start", "failed plan reports the blocked start and clears the previous endpoint");
        Check(route.Advance(player,null,grid).Count == 0, "route switch clears planned points");

        var split = new Poe2Live.TerrainData((byte[])grid.Walkable.Clone(), 64, 64);
        Array.Clear(split.Walkable, 30 * 64, 64);
        route.BeginVisit();
        await Until(() => { route.Advance(player, objective, split); return route.State == "no-path"; });
        Check(route.NoPathReason == "disconnected-goal" && route.ConsumeTerrainRefresh(),
            "checkpoint: disconnected snapshot requests fresh terrain");
        route.Reset();
        await Until(() => route.Advance(player, objective, grid).Count > 0);
        Check(route.State == "ready" && route.EndGap == 0 && !route.ConsumeTerrainRefresh(),
            "checkpoint: fresh terrain restores the same goal");
        route.BeginVisit();
        await Until(() => { route.Advance(player, objective, blocked); return route.State == "no-path"; });
        Check(!route.ConsumeTerrainRefresh(), "checkpoint: other failures do not consume the refresh");
        route.Reset();
        await Until(() => { route.Advance(player, objective, split); return route.State == "no-path"; });
        Check(route.ConsumeTerrainRefresh(), "checkpoint: another load re-arms recovery");
        route.Reset();
        await Until(() => { route.Advance(player, objective, split); return route.State == "no-path"; });
        Check(!route.ConsumeTerrainRefresh(), "checkpoint: real disconnection stays blocked without a refresh loop");
        route.BeginVisit();
        await Until(() => { route.Advance(player, objective, split); return route.State == "no-path"; });
        Check(route.ConsumeTerrainRefresh(true, 100), "Doryani: initial recovery");
        route.Reset();
        await Until(() => { route.Advance(player, objective, split); return route.State == "no-path"; });
        Check(!route.ConsumeTerrainRefresh(true, 200) && route.ConsumeTerrainRefresh(true, 1600) &&
            !route.ConsumeTerrainRefresh(true, 5000), "Doryani: settled grid only once while stationary");
        route.Reset();
        await Until(() => route.Advance(player, objective, grid).Count > 0);
        Check(route.State == "ready" && route.EndGap == 0, "Doryani: same arena reachable after grid settles");
        var guide = new CampaignGuide();
        guide.Enter("G5_11", 1);
        Check(guide.UsesEntities && guide.WantsEntity("Metadata/Objects/KeyBustDispenser4") &&
            !guide.WantsEntity("Metadata/Items/WorldItem"), "only campaign objects enter guidance");
        // Exercise the real layered window on a dedicated thread per start, like the WPF host.
        // Keep the synthetic map away from other windows and never attach to a game.
        var anchor = new Window
        {
            WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false,
            Width = 350, Height = 300, Left = -5000, Top = -5000
        };
        anchor.Show();
        var hwnd = new System.Windows.Interop.WindowInteropHelper(anchor).Handle;
        try
        {
            for (int pass = 1; pass <= 2; pass++)
            {
                await Task.Factory.StartNew(() =>
                {
                    using var overlay = OverlayWindow.Create();
                    using var renderer = new OverlayRenderer(overlay);
                    Check(OverlayRenderer.BannerLines("Цель", "Поиск", "Предмет") == ("Цель", "Поиск", "Предмет") &&
                        OverlayRenderer.BannerLines("Цель", " Цель ", "Цель") == ("Цель", null, null) &&
                        OverlayRenderer.BannerLines("—", "Руны", "Руны") == ("Руны", null, null) &&
                        OverlayRenderer.BannerLines(null, null, "Предмет") == ("Предмет", null, null) &&
                        OverlayRenderer.BannerLines(null, " ", "—") == default,
                        "one bottom banner removes duplicate, empty and placeholder lines");
                    foreach (var key in new[]{"captainRoom","captainFight","darkMists","shark","yama","blight","blightCore","armando","armandoRoom"})
                        Check(QuestIcons.Resolve(key, null) == QuestIcon.Boss, "boss icon " + key);
                    foreach (var key in new[]{"verisium","mapDannig","runeDannig","tujen","tujenSummon"})
                        Check(QuestIcons.Resolve(key, null) == QuestIcon.Talk, "dialogue icon " + key);
                    Check(QuestIcons.Resolve("captainPortal", null) == QuestIcon.Portal &&
                        QuestIcons.Resolve(null, "Dark Mists → Омнифобия → Туджен") == QuestIcon.Boss &&
                        QuestIcons.Resolve(null, "Данниг → шипы из веризия") == QuestIcon.Talk &&
                        QuestIcons.Resolve("pickup/Verisium", null) == QuestIcon.Ore &&
                        QuestIcons.Resolve("kopecDoor", null) == QuestIcon.Exit, "portal, ore and exit keep separate icons");
                    Check(overlay.TrackGameWindow(hwnd) && overlay.PumpMessages(), "native overlay start " + pass);
                    renderer.Draw(player, new Poe2Live.MapUi(true,0,0,1), 1, grid, [tile],
                        [(8,9), (52,42)], null, null);
                    Check(renderer.DrawnSegments > 0, "map segments counted");
                    renderer.Draw(player, new Poe2Live.MapUi(false,0,0,1), 1, null, [],
                        [(8,9), (52,42)], new POE2Radar.Core.Game.Vector3(),
                        [.001f,0,0,0, 0,.001f,0,0, 0,0,1,0, 0,0,0,1], compassTarget: new Vec(52,42));
                    Check(renderer.DrawnSegments > 0, "world segments counted");
                    void Bearing((int, int)[] path, Vec? target) =>
                        renderer.Draw(player, new Poe2Live.MapUi(false,0,0,1), 1, null, [], path,
                            new POE2Radar.Core.Game.Vector3(), [.001f,0,0,0, 0,.001f,0,0, 0,0,1,0, 0,0,0,1],
                            compassTarget: target);
                    foreach (var path in new (int, int)[][] { [(8,50)], [(8,-50)], [] })
                    {
                        Bearing(path, new Vec(100,9));
                        Check(renderer.CompassDirection == Vec.UnitX, "compass follows final goal across replans");
                    }
                    Bearing([(8,50)], null);
                    Check(renderer.DrawnSegments == 0, "no compass from stale route without goal");
                    Bearing([(8,50)], player);
                    Check(renderer.DrawnSegments == 0, "no direction at goal");
                    foreach (var navMode in Enum.GetValues<NavigationMode>())
                    {
                        renderer.Draw(player, new Poe2Live.MapUi(false,0,0,1), 1, null, [], [(8,9), (52,42)],
                            new POE2Radar.Core.Game.Vector3(), [.001f,0,0,0, 0,.001f,0,0, 0,0,1,0, 0,0,0,1],
                            objective: "Поднимитесь на следующий этаж", navigation: navMode, objectiveKey: "kopecStairs",
                            compassTarget: new Vec(52,42));
                        Check(navMode == NavigationMode.Compass ? renderer.DrawnSegments == 1 : renderer.DrawnSegments >= 2,
                            "world navigation " + navMode);
                        Check(renderer.CornerSegments == 0, "hidden corner map " + navMode);
                        var mini = new Poe2Live.CornerMap(overlay.Width-160, 5, 150, 150, .5f);
                        renderer.Draw(player, new Poe2Live.MapUi(false,0,0,1,mini), 1, null, [], [(12,10),(8000,10),(8100,10)],
                            null, null, navigation: navMode);
                        Check(renderer.CornerSegments == 2, "corner route includes edge and skips outside segment " + navMode);
                        renderer.Draw(player, new Poe2Live.MapUi(true,0,0,1,mini), 1, null, [], [(8,9), (52,42)],
                            null, null, navigation: navMode);
                        Check(renderer.CornerSegments == 0, "full map suppresses corner line " + navMode);
                        Check(renderer.DrawnSegments == 2, "map always draws a continuous route " + navMode);
                    }
                    renderer.Draw(player, new Poe2Live.MapUi(false,0,0,1), 1, null, [], [(52,42)], null, null);
                    Check(renderer.DrawnSegments == 0, "camera loss clears drawn segment count");
                    var waypoint = new Poe2Live.TravelHighlight(new Vec(1058, 107), new Vec(69, 69), "Сюда · Грелвуд");
                    var near = OverlayRenderer.TravelArrow(waypoint, 0);
                    var far = OverlayRenderer.TravelArrow(waypoint, 500);
                    Check(near.Tip == new Vec(1092.5f, 100) && near.Tip.Y - far.Tip.Y == 6 &&
                        far.Tip.Y - far.Tail.Y == 16 && far.CaptionTop + 23 < far.Tail.Y &&
                        near == OverlayRenderer.TravelArrow(waypoint, 1000), "arrow: smooth one-second cycle above the target");
                    var edge = waypoint with { TopLeft = new Vec(120, 10) };
                    var below = OverlayRenderer.TravelArrow(edge, 500);
                    Check(below.Tip.Y == 92 && below.Tail.Y == 108 && below.CaptionTop > below.Tail.Y,
                        "arrow: point up from below when close to the top edge");
                    renderer.Draw(player, new Poe2Live.MapUi(false,0,0,1), 1, null, [], [], null, null, edge);
                    var home = new CampaignCue(null, "В город · Ренли");
                    var (message, mode) = QuestSession.PortalCaption(home, null);
                    Check(message == home.Label && mode == "caption" &&
                        QuestSession.PortalCaption(home, new Poe2Live.TravelHighlight(new(80, 90), new(30, 30), home.Label)) == (null, "button") &&
                        QuestSession.PortalCaption(new("G1_4", "Сюда · Грелвуд"), null) == (null, null) &&
                        QuestSession.PortalCaption(null, null) == (null, null), "portal: single cue, never replace waypoint " + pass);
                    foreach (var onMap in new[] { true, false })
                        renderer.Draw(player, new Poe2Live.MapUi(onMap,0,0,1), 1, null, [], [], null, null, hint: message);
                    Check(overlay.PumpMessages() && renderer.DrawnSegments == 0, "portal: HUD fallback without a line " + pass);
                    foreach (var caption in new[] { "В город · Ренли", "Сюда · Грелвуд" })
                        renderer.Draw(player, new Poe2Live.MapUi(false,0,0,1), 1, null, [], [], null, null,
                            new Poe2Live.TravelHighlight(new Vec(120,100), new Vec(36,24), caption));
                    Check(overlay.PumpMessages(), "portal and waypoint captions rendered " + pass);
                    Check(OverlayRenderer.ObjectiveCaptionTop(912, 895.5f, 23) == 866.5f,
                        "objective caption sits above the measured experience bar " + pass);
                    renderer.Draw(player, new Poe2Live.MapUi(false,0,0,1), 1, null, [], [], null, null,
                        objective: "В Охотничьи угодья → фермы Огама", experienceBarTop: overlay.Height - 16);
                    Check(overlay.PumpMessages() && renderer.DrawnSegments == 0,
                        "objective caption is visible without a route line " + pass);
                    foreach (var onMap in new[] { true, false })
                        renderer.Draw(new(100,100), new Poe2Live.MapUi(onMap,0,0,1), 1, null, [], [], null, null,
                            hint: "Ищите ржавые обелиски · соберите 3 руны");
                    Check(overlay.PumpMessages() && renderer.DrawnSegments == 0,
                        "Red Vale: search caption without a fabricated line " + pass);
                    const string item = "Реликвия клана Кабалы · убивайте монстров по пути   |   Книга +2 · Кабала";
                    foreach (var onMap in new[] { true, false })
                    {
                        renderer.Draw(player, new Poe2Live.MapUi(onMap,0,0,1), 1, null, [], [], null, null,
                            hint: message, objective: "Кабала", itemHint: item);
                        Check(overlay.PumpMessages() && renderer.DrawnSegments == 0,
                            $"item and portal captions without a route, map={onMap}, pass={pass}");
                    }
                    renderer.Draw(player, new Poe2Live.MapUi(true,0,0,1), 1, grid, [tile],
                        [(8,9), (52,42)], null, null, objective: "Подобрать реликвию клана Кабалы", itemHint: item);
                    Check(overlay.PumpMessages() && renderer.DrawnSegments > 0, "item hint preserves pickup line " + pass);
                    renderer.Clear();
                    Check(overlay.PumpMessages(), "terrain, tile, map and world lines rendered " + pass);
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
        }
        finally { anchor.Close(); }
        var types = typeof(QuestWindow).Assembly.GetTypes();
        Check(!types.Any(t => t.Name is "RadarApp" or "ApiServer" or "PriceBook"
            or "AtlasIconCache" or "DashboardHtml"), "quest assembly excludes the full application modules");
    }
}
