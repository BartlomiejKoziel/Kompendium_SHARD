using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using HERALD.Models;
using HERALD.Services;
using HERALD.Widgets;

namespace HERALD;

public partial class MainWindow : Window, IHeraldSession
{
    private readonly IncidentEngine _incidentEngine = new();
    private readonly SerialService _serialService = new();
    private readonly AudioService _audioService = new();
    private readonly TruthwatcherService _truthwatcherService = new();
    private readonly TruthwatcherHost _truthwatcherHost;
    private readonly TelegramService _telegramService = new();
    private ScenarioConfig? _scenario;
    private readonly DispatcherTimer _clockTimer;

    private readonly Dictionary<string, IWidget> _stationWidgets = new();

    private readonly Dictionary<string, string> _moduleState = new();

    private readonly HashSet<string> _resolvedThisMission = new();
    private bool _isFullscreen = true;

    public MainWindow()
    {
        InitializeComponent();  //wczytanie i zbudowanie ui z pliku .xaml

        _stationWidgets["MODULE_02_POTEN"] = RadarWidget;   //przypisanie modułów do widgetów
        _stationWidgets["MODULE_03_SW"] = PowerWidget;
        _stationWidgets["MODULE_04_AI"] = CommsWidget;

        SubscribeEngineEvents();    //zasubskrybowanie slinika gry i SerialService
        SubscribeSerialEvents();

        _truthwatcherHost = new TruthwatcherHost(_truthwatcherService);
        //fasada: wstrzyknięcie referencji do silnika gry, USB i UI panelu webowego
        _truthwatcherService.Attach(Dispatcher, _incidentEngine, _serialService, this);
        _telegramService.Attach(Dispatcher, _incidentEngine, _truthwatcherService, this);

        InitSerialPort();   //inicjalizacja portu serial

        ConsoleWidget.OnCommandSubmitted += (cmd) =>  //odebranie tesktu wpisanego przez graczy i przesłanie do MG
        {
            if (string.IsNullOrWhiteSpace(cmd)) return;

            _audioService.PlayClick();
            _truthwatcherService.AddChat("GRACZE", cmd);
        };
        //uruchomienie zegara głównego
        _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _clockTimer.Tick += GameLoopTimer_Tick;
        _clockTimer.Start();
        UpdateClockDisplay();

        _truthwatcherHost.Start();  //uruchomienie serwera truthwatcher
        FillTruthwatcherOverlayUrls();  //wypisanie adresów ip panelu web
        LoadAndStartTelegram(); //uruchomienie bota telegram
    }

    private void InitSerialPort()
    {
        string[] ports = SerialService.GetAvailablePorts();
        if (ports.Length == 0)
        {
            _truthwatcherService.AddGameLog("USB", "Brak portów COM. HERALD czeka na wpięcie Gateway.");
        }
        else
        {
            _truthwatcherService.AddGameLog("USB", "Wyszukiwanie Gateway na: " + string.Join(", ", ports) + ".");
        }

        Task.Run(() =>  //uruchomienie osobnego wątku do wykrycia i podłączenia Gateway po USB
        {
            string? found = _serialService.DetectAndConnect(out string error);
            if (found != null)
            {
                _truthwatcherService.AddGameLog("USB", "Gateway znaleziony na " + found + ".");
            }
            else
            {
                _truthwatcherService.AddGameLog("USB", error);
            }
        });
    }

    private void SubscribeSerialEvents()    //metoda do subskrypcji serial
    {

        _serialService.OnMessageReceived += (moduleId, payload) =>
        {
            Dispatcher.InvokeAsync(() =>
            {
                HandleModuleFrame(moduleId, payload);
            });
        };

        _serialService.OnLog += (log) =>
        {
            _truthwatcherService.AddGameLog("USB", log);
        };
    }

    private void SubscribeEngineEvents()    //metoda do subskrypcji silnika gry
    {

        _incidentEngine.OnIncidentTriggered += (incident) =>    //procedura wybuchu nowej awarii w grze
        {
            //włączenie audio alarmu
            _audioService.PlayAlarm();
            //włączenie awarii na widgecie awarii
            AlarmWidget.SetAlarm(true, incident.AlarmTitle, incident.RemainingSeconds);
            AlarmWidget.SetAcknowledgeState(false);
            ConsoleWidget.AppendLog(incident.TerminalAlert, "ALARM");
            //wysłanie polecenia do modułu_01 żeby zaczęły się kręcić koguty
            _serialService.SendCommand("MODULE_01_START", "ALARM_ON");
            //wysłanie polecenia do modułu docelowego żeby rozpoczął zagadkę
            _serialService.SendCommand(incident.TargetStation, "START");
            SetModuleState(incident.TargetStation, "PLAYING");
            //zaktualizowanie ikonek awarii na pasku vitals
            VitalsBar.SetSubsystemIncident(incident.TargetStation, true);
            VitalsBar.SetDrainFloors(_incidentEngine.DrainHullFloor, incident.TargetStation, _incidentEngine.DrainSubFloor);
            RefreshVitalsFromEngine();
            //jeśli uszkodzony moduł posiada przypisany kafelek w UI, przełączamy go w tryb awarii z odliczaniem czasu
            if (_stationWidgets.ContainsKey(incident.TargetStation))
            {
                _stationWidgets[incident.TargetStation].SetIncidentState(true, incident.AlarmTitle, "", incident.RemainingSeconds);
            }
        };

        _incidentEngine.OnIncidentPanic += (incident) =>    //procedura gdy panika (mało czasu do końca)
        {
            _audioService.PlayPanic();
            ConsoleWidget.AppendLog($"OSTRZEŻENIE: Pozostało {incident.RemainingSeconds}s na naprawę podsystemu!", "ALARM");
            _serialService.SendCommand("MODULE_01_START", "ALARM_ON");
        };
        //procedura gdy moduł nie zosatnie naprawiony
        _incidentEngine.OnIncidentFailed += (incident, hullPenalty, subPenalty) =>
        {
            _audioService.PlayFailure();

            _serialService.SendCommand("MODULE_01_START", "ALARM_OFF");
            _serialService.SendCommand(incident.TargetStation, "RESET");
            SetModuleState(incident.TargetStation, "LOBBY");

            RefreshVitalsFromEngine();
            VitalsBar.SetSubsystemIncident(incident.TargetStation, false);

            int newSubHp = _incidentEngine.StationHealth.ContainsKey(incident.TargetStation)
                ? _incidentEngine.StationHealth[incident.TargetStation]
                : 0;

            ConsoleWidget.AppendLog($"Kadłub −{hullPenalty}%, podsystem −{subPenalty}% (zostało {newSubHp}%).", "USZKODZENIE");

            if (_incidentEngine.IsGameOver)
            {
                return;
            }

            AlarmWidget.SetAlarm(false, "", 0);

            if (_stationWidgets.ContainsKey(incident.TargetStation) && newSubHp > 0)
            {
                _stationWidgets[incident.TargetStation].ResetWidget();
            }
        };

        _incidentEngine.OnStationDestroyed += (stationId) =>
        {
            _audioService.PlayFailure();
            _truthwatcherService.AddGameLog("SILNIK", $"MODUŁ [{stationId}] zniszczony (0% HP).");

            if (_stationWidgets.ContainsKey(stationId))
            {
                _stationWidgets[stationId].SetDestroyed();
            }
        };

        _incidentEngine.OnIncidentResolved += (incident, hullLost, subLost) => //procedura gdy moduł naprawiony
        {
            _audioService.PlaySuccess();
            //wyłączenie alarmów
            AlarmWidget.SetAlarm(false, "", 0);
            VitalsBar.ClearAllAlarms();
            RefreshVitalsFromEngine();
            _serialService.SendCommand("MODULE_01_START", "ALARM_OFF");

            _resolvedThisMission.Add(incident.TargetStation);
            SetModuleState(incident.TargetStation, "SOLVED");

            ConsoleWidget.AppendLog(
                $"Awaria [{incident.AlarmTitle}] naprawiona! Straty w trakcie awarii: Kadłub -{hullLost} HP, {incident.TargetStation} -{subLost} HP.", "SUKCES");

            if (_stationWidgets.ContainsKey(incident.TargetStation))    //zresetowanie widgeta modułu który miał awarię
            {
                _stationWidgets[incident.TargetStation].ResetWidget();
            }
        };

        _incidentEngine.OnGameOver += (reason) =>   //procedura po game over
        {
            _audioService.PlayFailure();
            _serialService.SendCommand("MODULE_01_START", "ALARM_OFF");
            ConsoleWidget.AppendLog($"KONIEC GRY: {reason}", "GAME OVER");
            ShowGameOver(reason);
        };

        AlarmWidget.OnAlarmAcknowledged += () =>    //procedura po przyjęciu awarii do wiadomości 
        {
            _audioService.PlayClick();
            _incidentEngine.AcknowledgeIncident();
            _serialService.SendCommand("MODULE_01_START", "ALARM_OFF");
            ConsoleWidget.AppendLog("Awaria przyjęta do wiadomości przez załogę. Wyciszono syreny.", "SYSTEM");
        };
    }
    //obsługa konkretnych komend. Każda komenda, z którą HERALD ma wchodzić w interakcję, musi zostać tutaj zarejestrowana
    private void HandleModuleFrame(string moduleId, string payload)
    {
        if (payload == "OFFLINE")
        {
            _incidentEngine.SetStationOnline(moduleId, false);
            _truthwatcherService.AddGameLog("OFFLINE", moduleId + " poza łącznością.");
            return;
        }

        _incidentEngine.SetStationOnline(moduleId, true);

        if (moduleId == "MODULE_01_START" && payload == "START")
        {

            if (_truthwatcherService.SessionPhase == HeraldSessionPhase.WaitingForArm)
            {
                _truthwatcherService.AddGameLog("SESJA", "Zignorowano START z Modułu 01 — sesja nieuzbrojona.");
                //moduł 01 sam przeszedł w PLAYING, cofnięcie go do LOBBY żeby można było wystartować ponownie
                _serialService.SendCommand("MODULE_01_START", "RESET");
                return;
            }

            if (!_incidentEngine.IsMissionStarted)
            {
                _truthwatcherService.SessionPhase = HeraldSessionPhase.Mission;
                _resolvedThisMission.Clear();
                _incidentEngine.StartMission();

                string startMsg = string.IsNullOrWhiteSpace(_scenario?.MissionStartMessage)
                    ? "Rozruch przyjęty. Misja rozpoczęta — systemy w trybie patrolu."
                    : _scenario.MissionStartMessage;

                _truthwatcherService.AddGameLog("SESJA", startMsg);
                ConsoleWidget.AppendLog(startMsg, "SYSTEM");
            }
            return;
        }

        if (moduleId == "MODULE_01_START" && (payload == "KEY:OFF" || payload == "KEY_OFF"))
        {
            if (_incidentEngine.IsMissionStarted && !_incidentEngine.IsGameOver && !_incidentEngine.IsPaused)
            {
                _incidentEngine.IsPaused = true;
                _truthwatcherService.SessionPhase = HeraldSessionPhase.Paused;
                _serialService.SendCommand("MODULE_01_START", "ALARM_OFF");
                TxtHeaderStatus.Text = "SYSTEM WSTRZYMANY (BRAK KLUCZA) ⏸";
                HeaderStatusBadge.Background = new SolidColorBrush(Color.FromRgb(80, 50, 0));
                TxtHeaderStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 186, 56));
                HeaderStatusBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 186, 56));
                _truthwatcherService.AddGameLog("SESJA", "Klucz główny wyjęty — misja WSTRZYMANA (PAUZA).");
                ConsoleWidget.AppendLog("UWAGA: Klucz główny wyjęty! Systemy wstrzymane (PAUZA).", "SYSTEM");
            }
            return;
        }

        if (moduleId == "MODULE_01_START" && (payload == "KEY:ON" || payload == "KEY_ON"))
        {
            if (_incidentEngine.IsMissionStarted && !_incidentEngine.IsGameOver && _incidentEngine.IsPaused)
            {
                _incidentEngine.IsPaused = false;
                _truthwatcherService.SessionPhase = HeraldSessionPhase.Mission;
                TxtHeaderStatus.Text = "STATUS: AKTYWNY ●";
                HeaderStatusBadge.Background = new SolidColorBrush(Color.FromRgb(0, 57, 18));
                TxtHeaderStatus.Foreground = new SolidColorBrush(Color.FromRgb(89, 250, 126));
                HeaderStatusBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(89, 250, 126));
                if (_incidentEngine.CurrentIncident != null && _incidentEngine.CurrentIncident.IsActive)
                {
                    _serialService.SendCommand("MODULE_01_START", "ALARM_ON");
                }
                _truthwatcherService.AddGameLog("SESJA", "Klucz główny włożony — misja WZNOWIONA.");
                ConsoleWidget.AppendLog("Klucz główny włożony. Wznowiono działanie systemów.", "SYSTEM");
            }
            return;
        }

        if (payload == "BOOT")
        {
            RestoreAfterPowerLoss(moduleId);
            return;
        }

        if (payload == "LOBBY" || payload == "PLAYING")
        {
            SetModuleState(moduleId, payload);
            return;
        }

        if (payload == "SOLVED")
        {
            var current = _incidentEngine.CurrentIncident;
            bool matchesActiveIncident = current != null && current.IsActive && current.TargetStation == moduleId;
            if (matchesActiveIncident)
            {
                SetModuleState(moduleId, "SOLVED");
                if (_stationWidgets.ContainsKey(moduleId))
                {
                    _stationWidgets[moduleId].UpdateTelemetry("SOLVED");
                }
                _truthwatcherService.AddGameLog("SILNIK", $"Moduł {moduleId} zgłosił SOLVED.");
                TryResolveIncident(moduleId);
            }
            else
            {
                _truthwatcherService.AddGameLog("SILNIK", $"Zignorowano spóźniony SOLVED z [{moduleId}].");
            }
            return;
        }

        if (payload == "PONG" || payload == "ONLINE")
        {
            return;
        }

        if (payload.StartsWith("ACK:"))
        {
            return;
        }

        _truthwatcherService.SetModuleTelemetry(moduleId, payload);

        if (_stationWidgets.ContainsKey(moduleId))
        {
            _stationWidgets[moduleId].UpdateTelemetry(payload);
        }
    }

    private void TryResolveIncident(string moduleId)    //sprawdza czy rozwiązany został poprawny moduł
    {
        bool resolved = _incidentEngine.Resolve(moduleId);
        if (!resolved && _incidentEngine.CurrentIncident != null)
        {
            _truthwatcherService.AddGameLog("SILNIK", $"Zgłoszono naprawę [{moduleId}], aktywna usterka: [{_incidentEngine.CurrentIncident.TargetStation}]");
        }
    }
    // automatyczne przywracanie stanu modułu 
    private void RestoreAfterPowerLoss(string moduleId)
    {
        bool isCurrentIncidentTarget = _incidentEngine.CurrentIncident != null
            && _incidentEngine.CurrentIncident.TargetStation == moduleId
            && _incidentEngine.CurrentIncident.IsActive;

        if (isCurrentIncidentTarget)    //w trakcie trwającej awarii
        {
            _serialService.SendCommand(moduleId, "START");
            SetModuleState(moduleId, "PLAYING");
            _truthwatcherService.AddGameLog("SILNIK", $"BOOT [{moduleId}]: przywracam PLAYING.");
            return;
        }

        bool incidentActive = _incidentEngine.CurrentIncident != null
            && _incidentEngine.CurrentIncident.IsActive;

        if (!incidentActive && _resolvedThisMission.Contains(moduleId)) // jeśli moduł był już wcześniej naprawiony w tej misji
        {
            _serialService.SendCommand(moduleId, "SOLVE");
            SetModuleState(moduleId, "SOLVED");
            _truthwatcherService.AddGameLog("SILNIK", $"BOOT [{moduleId}]: przywracam SOLVE.");
            return;
        }
        _truthwatcherService.AddGameLog("SILNIK", $"BOOT [{moduleId}]: czuwanie, bez zagadki.");
    }

    public string GetModuleState(string id)
    {
        lock (_moduleState)
        {
            return _moduleState.TryGetValue(id, out string? state) ? state : "UNKNOWN";
        }
    }

    public void SetModuleState(string moduleId, string state)
    {
        lock (_moduleState)
        {
            _moduleState[moduleId] = state;
        }
    }

    private void UpdateClockDisplay()
    {
        TxtClock.Text = DateTime.Now.ToString("HH:mm:ss");
    }
    //główna pętla gry: aktualizuje czas, wykonuje krok silnika awarii, odświeża paski HP i licznik alarmu
    private void GameLoopTimer_Tick(object? sender, EventArgs e)
    {
        UpdateClockDisplay();

        if (!_incidentEngine.IsGameOver)
        {
            _incidentEngine.Loop();
        }

        RefreshVitalsFromEngine();

        if (_incidentEngine.CurrentIncident != null && _incidentEngine.CurrentIncident.IsActive)
        {
            var inc = _incidentEngine.CurrentIncident;
            AlarmWidget.SetAlarm(true, inc.AlarmTitle, inc.RemainingSeconds);

            // Odświeżenie licznika czasu bezpośrednio na kafelku stacji
            if (_stationWidgets.TryGetValue(inc.TargetStation, out IWidget? widget))
            {
                widget.SetIncidentState(true, inc.AlarmTitle, "", inc.RemainingSeconds);
            }
        }
    }

    private void RefreshVitalsFromEngine()  //aktualizacja pasków vitals
    {
        VitalsBar.SetHullHp(_incidentEngine.HullHp);
        foreach (var pair in _incidentEngine.StationHealth)
        {
            VitalsBar.SetSubsystemHp(pair.Key, pair.Value);
        }

        if (_incidentEngine.IsHpDraining)
        {
            VitalsBar.SetDrainFloors(_incidentEngine.DrainHullFloor, _incidentEngine.DrainStation, _incidentEngine.DrainSubFloor);
        }
        else
        {
            VitalsBar.ClearDrainFloors();
        }
    }

    private void ApplyStationTexts(ScenarioConfig scenario)
    {
        foreach (StationConfig station in scenario.Stations)
        {
            if (_stationWidgets.TryGetValue(station.StationId, out IWidget? widget))
            {
                widget.ApplyStationTexts(station);
            }
            else if (station.StationId == "MODULE_01_START")
            {
                AlarmWidget.ApplyStationTexts(station);
            }
        }
    }

    private void ApplyGameOverTexts(GameOverConfig texts)
    {
        TxtGameOverHeadline.Text = texts.Headline;
        TxtGameOverSubtitle.Text = texts.Subtitle;
        TxtGameOverFooter.Text = texts.Footer;
    }

    private void ShowGameOver(string reason)    //ekran game over
    {
        var texts = _scenario?.GameOver ?? new GameOverConfig();    //pobranie tekstów i zabezpieczenie przed pustym obiektem
        ApplyGameOverTexts(texts);
        TxtGameOverReason.Text = reason;
        GameOverOverlay.Visibility = Visibility.Visible;
        TxtHeaderStatus.Text = texts.HeaderStatus;
        TxtHeaderStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 180, 171));
        HeaderStatusBadge.Background = new SolidColorBrush(Color.FromRgb(96, 0, 5));
        HeaderStatusBadge.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 180, 171));
    }
    // ukryty skrót pełnego ekranu: Esc + F11 + Spacja
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool isEsc = Keyboard.IsKeyDown(Key.Escape);
        bool isSpace = Keyboard.IsKeyDown(Key.Space);
        bool isF11 = Keyboard.IsKeyDown(Key.F11);

        if (isEsc && isSpace && isF11)
        {
            ToggleFullscreen();
            e.Handled = true;
        }
    }

    private void ToggleFullscreen() //przełącz pełny ekran
    {
        if (_isFullscreen)
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = WindowState.Normal;
            _isFullscreen = false;
        }
        else
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            _isFullscreen = true;
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            if (_serialService != null && _serialService.IsConnected())
            {
                _serialService.SendCommand("ALL", "RESET");
                Thread.Sleep(150); // odczekanie na wysłanie pakietu przez port szeregowy
            }
        }
        catch { }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)   //procedura wyłączania
    {
        try
        {
            _serialService?.Disconnect();
            _truthwatcherHost?.Stop();
            _telegramService?.Stop();
        }
        finally
        {
            base.OnClosed(e);
        }
    }
    //ładowanie danych ze scenariusza JSON do gry
    public void ApplyLoadedScenario(ScenarioConfig scenario, string scenarioFileName)
    {
        _scenario = scenario;
        _truthwatcherService.HeaderTitle = scenario.HeaderTitle;
        _truthwatcherService.ScenarioFileName = scenarioFileName;
        string sender = (string.IsNullOrWhiteSpace(scenario.SenderName) ? "MISTRZ GRY" : scenario.SenderName).Trim().ToUpperInvariant();
        _truthwatcherService.SenderName = sender;
        _telegramService.SenderName = sender;

        _truthwatcherService.SetVitalsMeta(scenario.Vitals.HullLabel, scenario.Vitals.Subsystems);

        Title = scenario.HeaderTitle;
        TxtBridgeTitle.Text = scenario.HeaderTitle;
        ApplyGameOverTexts(scenario.GameOver);
        VitalsBar.SetHullLabel(scenario.Vitals.HullLabel);
        VitalsBar.ApplySubsystemBars(scenario.Vitals.Subsystems);
        VitalsBar.SetHullHp(scenario.Vitals.InitialHullHp);
        ConsoleWidget.SetTitle(scenario.ConsoleTitle);
        ApplyStationTexts(scenario);

        ConsoleWidget.AppendLog(scenario.StartupMessage, "SYSTEM");
        //ConsoleWidget.AppendLog("Sesja uzbrojona. Przekręć kluczyk i wciśnij przycisk na Module 01, aby rozpocząć misję.", "SYSTEM");
        //załadowanie scenariusza do silnika gry
        _incidentEngine.OnInit(scenario);
        RefreshVitalsFromEngine();
        //uzbrojenie sesji
        ArmWaitOverlay.Visibility = Visibility.Collapsed;
        _truthwatcherService.SessionPhase = HeraldSessionPhase.Armed;
        _truthwatcherService.AddGameLog("SESJA", $"Uzbrojono scenariusz: {scenarioFileName}");
    }

    private void FillTruthwatcherOverlayUrls()  //wypisywanie adresów panelu webowego na ekran
    {
        var parts = new List<string>();
        parts.Add("http://127.0.0.1:5000");
        try
        {
            foreach (IPAddress ip in Dns.GetHostAddresses(Dns.GetHostName()))
            {
                if (ip.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }
                if (IPAddress.IsLoopback(ip))
                {
                    continue;
                }
                string s = ip.ToString();
                if (s.StartsWith("169.254."))
                {
                    continue;
                }
                parts.Add("http://" + s + ":5000");
            }
        }
        catch
        {
        }

        TxtTruthwatcherUrls.Text = string.Join("   |   ", parts);
    }

    public void AppendBridgeChat(string from, string text)
    {
        Dispatcher.InvokeAsync(() =>
        {
            ConsoleWidget.AppendLog(text, from);
        });
    }

    private void LoadAndStartTelegram()
    {
        try
        {
            string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "telegram_config.json");
            if (!File.Exists(configPath))
            {
                string alt1 = Path.Combine(Directory.GetCurrentDirectory(), "telegram_config.json");
                string alt2 = Path.Combine(Directory.GetCurrentDirectory(), "HERALD", "telegram_config.json");
                if (File.Exists(alt1)) configPath = alt1;
                else if (File.Exists(alt2)) configPath = alt2;
            }

            if (File.Exists(configPath))
            {
                string json = File.ReadAllText(configPath, Encoding.UTF8);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("bot_token", out var tokenProp))
                {
                    string token = tokenProp.GetString() ?? "";
                    long chatId = 0;
                    if (doc.RootElement.TryGetProperty("default_chat_id", out var chatProp))
                    {
                        chatId = chatProp.GetInt64();
                    }
                    if (!string.IsNullOrWhiteSpace(token))
                    {
                        _ = _telegramService.StartAsync(token, chatId);
                    }
                }
            }
            else
            {
                var def = new { bot_token = "", default_chat_id = 0 };
                File.WriteAllText(configPath, JsonSerializer.Serialize(def, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
            }
        }
        catch (Exception ex)
        {
            _truthwatcherService.AddGameLog("TELEGRAM", $"Błąd odczytu konfiguracji: {ex.Message}");
        }
    }
}
