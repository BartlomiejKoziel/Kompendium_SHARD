using System;
using System.Collections.Generic;
using System.Windows.Threading;
using HERALD.Models;

namespace HERALD.Services;

public class TruthwatcherService
{
    private Dispatcher? _dispatcher;
    private IncidentEngine? _engine;
    private SerialService? _serial;
    private IHeraldSession? _session;

    public HeraldSessionPhase SessionPhase { get; set; } = HeraldSessionPhase.WaitingForArm;
    public string ScenarioFileName { get; set; } = "";
    public string HeaderTitle { get; set; } = "HERALD";
    public string HullLabel { get; set; } = "KADŁUB";
    public string SenderName { get; set; } = "MISTRZ GRY";
    private readonly List<SubsystemHpInfo> _subsystemMeta = new();  //przechowywanie metadanych podsystemów
    private readonly List<GameLogEntry> _gameLogs = new();  //przechowywanie logów w pamięci ram
    private readonly List<ChatMessage> _chat = new();   //przechowywanie wiadomości z chatu
    private readonly object _logLock = new();   //klucz dostępu do zapisywania logów
    private readonly object _cmdLock = new();   //klucz dostępu do wydawania komend
    private readonly List<PreflightReport> _preflightReports = new();   //przechowywanie raporów preFlight
    private bool _preflightRunning;
    private readonly Dictionary<string, string> _moduleTelemetry = new();
    private string _aiCurrentPuzzle = "";
    private int _aiCurrentStreak = 0;

    public void SetModuleTelemetry(string moduleId, string payload)
    {
        lock (_moduleTelemetry)
        {
            if (moduleId == "MODULE_04_AI")
            {
                if (payload.StartsWith("PUZ:"))
                {
                    _aiCurrentPuzzle = payload;
                }
                else if (payload.StartsWith("STREAK:"))
                {
                    if (int.TryParse(payload.Substring(7).Trim(), out int s))
                    {
                        _aiCurrentStreak = s;
                    }
                }
                else if (payload == "WRONG")
                {
                    _aiCurrentStreak = 0;
                }
                else if (payload == "SOLVED")
                {
                    _aiCurrentStreak = 6;
                }

                if (!string.IsNullOrEmpty(_aiCurrentPuzzle))
                {
                    _moduleTelemetry[moduleId] = $"{_aiCurrentPuzzle}|STREAK:{_aiCurrentStreak}";
                }
                else
                {
                    _moduleTelemetry[moduleId] = payload;
                }
            }
            else
            {
                _moduleTelemetry[moduleId] = payload;
            }
        }
    }

    public void SetVitalsMeta(string hullLabel, List<SubsystemBarConfig> bars)
    {   //ustawienie nazwy paska głównego
        HullLabel = string.IsNullOrWhiteSpace(hullLabel) ? "KADŁUB" : hullLabel;
        _subsystemMeta.Clear(); //wyczyszczenie starej konfiguracji
        if (bars == null)
        {
            return;
        }

        foreach (SubsystemBarConfig bar in bars)    //zapełnienie pól podsystemów danymi z JSON
        {
            if (string.IsNullOrEmpty(bar.StationId))
            {
                continue;
            }

            _subsystemMeta.Add(new SubsystemHpInfo
            {
                StationId = bar.StationId,
                Label = string.IsNullOrEmpty(bar.Label) ? bar.StationId : bar.Label
            });
        }
    }
    //fasada: wstrzyknięcie referencji do: UI, dispatchera, silnika gry, portu USB i kontraktu sesji
    public void Attach(Dispatcher dispatcher, IncidentEngine engine, SerialService serial, IHeraldSession session)
    {
        _dispatcher = dispatcher;
        _engine = engine;
        _serial = serial;
        _session = session;
    }

    public void AddGameLog(string source, string text)  //dodawanie loga do pamięci ram, zapisywanie do pliku w SerialService
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        // Filtrowanie zbędnych, niskopoziomowych komunikatów PING/PONG i szumu radiowego USB na ekranie MG
        string upper = text.ToUpperInvariant();
        if ((source.Equals("USB", StringComparison.OrdinalIgnoreCase) && (upper.Contains("PING") || upper.Contains("PONG") || upper.Contains("DISCOVERY")))
            || upper.StartsWith("[GATEWAY]") || upper.Contains("WYSZUKIWANIE GATEWAY"))
        {
            return;
        }

        lock (_logLock)
        {
            _gameLogs.Add(new GameLogEntry
            {
                Time = DateTime.Now.ToString("HH:mm:ss"),
                Source = source,
                Text = text
            });

            if (_gameLogs.Count > 200)
            {
                _gameLogs.RemoveAt(0);
            }
        }
    }

    public event Action<string, string>? OnChatAdded;

    public void AddChat(string from, string text)   //dodawanie wiadomości chatu do pamięci ram
    {
        lock (_logLock)
        {
            _chat.Add(new ChatMessage
            {
                Time = DateTime.Now.ToString("HH:mm:ss"),
                From = from,
                Text = text
            });

            if (_chat.Count > 100)
            {
                _chat.RemoveAt(0);
            }
        }

        OnChatAdded?.Invoke(from, text);
    }

    public GameState GetState() //tworzy zapis stanu podsystemów (.NET, silnika gry, portu USB i logów), pakuje w obiekt gameState i wysyła do serwera web
    {
        var gameState = new GameState
        {
            Phase = SessionPhase.ToString(),
            ScenarioFile = ScenarioFileName,
            HeaderTitle = HeaderTitle,
            UsbConnected = _serial?.IsConnected() ?? false,
            UsbPort = _serial?.ConnectedPortName ?? "",
            SerialDetecting = _serial?.IsDetecting ?? false,
            MissionStarted = _engine?.IsMissionStarted ?? false,
            GameOver = _engine?.IsGameOver ?? false,
            HullHp = _engine?.HullHp ?? 100,
            HullLabel = HullLabel,
            SecondsToNextIncident = _engine?.SecondsToNextIncident ?? 0
        };

        try
        {
            foreach (string port in SerialService.GetAvailablePorts())
            {
                gameState.SerialPorts.Add(port);
            }
        }
        catch
        {
        }

        if (_engine != null && _engine.IsHpDraining)
        {
            gameState.HullFloorHp = _engine.DrainHullFloor;
        }

        foreach (SubsystemHpInfo meta in _subsystemMeta)
        {
            int hp = 100;
            if (_engine != null && _engine.StationHealth.ContainsKey(meta.StationId))
            {
                hp = _engine.StationHealth[meta.StationId];
            }

            bool inAlarm = _engine?.CurrentIncident != null
                && _engine.CurrentIncident.IsActive
                && _engine.CurrentIncident.TargetStation == meta.StationId;

            int? floorHp = null;
            if (_engine != null && _engine.IsHpDraining && _engine.DrainStation == meta.StationId)
            {
                floorHp = _engine.DrainSubFloor;
            }

            gameState.Subsystems.Add(new SubsystemHpInfo
            {
                StationId = meta.StationId,
                Label = meta.Label,
                Hp = hp,
                FloorHp = floorHp,
                InAlarm = inAlarm
            });
        }

        lock (_logLock)
        {
            gameState.IsPreflightRunning = _preflightRunning;
            gameState.Preflight = new List<PreflightReport>(_preflightReports);
        }

        if (_engine?.CurrentIncident != null && _engine.CurrentIncident.IsActive)
        {
            gameState.CurrentIncident = new ActiveIncidentInfo
            {
                AlarmTitle = _engine.CurrentIncident.AlarmTitle,
                TargetStation = _engine.CurrentIncident.TargetStation,
                RemainingSeconds = _engine.CurrentIncident.RemainingSeconds
            };
        }

        string[] moduleIds = { "MODULE_01_START", "MODULE_02_POTEN", "MODULE_03_SW", "MODULE_04_AI" };
        foreach (string id in moduleIds)
        {
            string state = _session?.GetModuleState(id) ?? "UNKNOWN";
            string link = _engine == null ? "unknown" : _engine.GetStationLink(id);
            string telemetry;
            lock (_moduleTelemetry)
            {
                telemetry = _moduleTelemetry.TryGetValue(id, out string? tel) ? tel : "";
            }

            gameState.ModulesStates.Add(new ModuleStatus
            {
                Id = id,
                State = state,
                Link = link,
                Online = link == "online",
                Telemetry = telemetry
            });
        }

        lock (_logLock)
        {
            gameState.GameLogs = new List<GameLogEntry>(_gameLogs);
            gameState.ChatHistory = new List<ChatMessage>(_chat);
        }

        return gameState;
    }

    public List<string> GetScenarios()  //skanuje dysk w poszukiwaniu scenariuszy i zwraca ich listę
    {
        var result = new List<string>();
        try
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory; //ścieżki do scenarios: obok pliku .exe i w IDE
            string binPath = System.IO.Path.Combine(baseDir, "Scenarios");
            string devPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(baseDir, "..", "..", "..", "Scenarios"));
            //wybranie ścieżki deweloperskiej jeśli istnieje. Jeśli nie,, katalog binarny
            string targetDir = System.IO.Directory.Exists(devPath) ? devPath : binPath;

            if (System.IO.Directory.Exists(targetDir))
            {   //przeszukiwanie katalogów w poszukiwaniu plików .json
                foreach (string file in System.IO.Directory.GetFiles(targetDir, "*.json"))
                {
                    string fileName = System.IO.Path.GetFileName(file);

                    if (!fileName.Equals("scenario_template.json", StringComparison.OrdinalIgnoreCase)) //ignorowanie templatki
                    {
                        result.Add(fileName);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            AddGameLog("SESJA", $"Błąd odczytu scenariuszy: {ex.Message}");
        }

        return result;
    }

    public ApiResponse Arm(string fileName) //metoda do uzbrajania systemu
    {   //sprawdzanie warunków
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return ApiResponse.Fail("Nie wybrano pliku scenariusza.");
        }

        if (fileName.Contains("..") || fileName.Contains("/") || fileName.Contains("\\"))
        {
            return ApiResponse.Fail("Niepoprawna nazwa pliku.");
        }

        if (SessionPhase == HeraldSessionPhase.Mission)
        {
            return ApiResponse.Fail("Misja już trwa — nie można zmienić scenariusza.");
        }

        if (_engine != null && _engine.IsGameOver)
        {
            return ApiResponse.Fail("Gra jest zakończona. Uruchom aplikację ponownie.");
        }
        //wyznaczanie ścieżki do pliku
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        string binPath = System.IO.Path.Combine(baseDir, "Scenarios", fileName);
        string devPath = System.IO.Path.GetFullPath(System.IO.Path.Combine(baseDir, "..", "..", "..", "Scenarios", fileName));

        string fullPath = System.IO.File.Exists(devPath) ? devPath : binPath;

        if (!System.IO.File.Exists(fullPath))
        {
            return ApiResponse.Fail($"Nie znaleziono pliku scenariusza: {fileName}");
        }
        //deserializacja scenariusza do obiektu ScenarioConfig
        var scenario = ScenarioDeserializer.Load(fullPath, out string? loadError);
        if (scenario == null || !string.IsNullOrEmpty(loadError))
        {
            return ApiResponse.Fail(loadError ?? "Błąd parsowania pliku JSON.");
        }

        if (_dispatcher == null || _session == null)
        {
            return ApiResponse.Fail("Mostek HERALD nie jest podpięty.");
        }

        try
        {   //przekazanie scenariusza do wątku UI
            ApiResponse? result = null;
            _dispatcher.Invoke(() =>
            {
                _session.ApplyLoadedScenario(scenario, fileName);
                result = ApiResponse.Success();
            });
            return result ?? ApiResponse.Fail("Uzbrojenie się nie powiodło.");
        }
        catch (Exception ex)
        {
            return ApiResponse.Fail("Błąd uzbrojenia: " + ex.Message);
        }
    }

    public ApiResponse TriggerIncident()   //ręczne wywołanie awarii przez MG
    {
        lock (_cmdLock) //zabezpieczenie żeby nie wydać dwóch komend naraz
        {
            if (SessionPhase != HeraldSessionPhase.Mission || _engine == null || !_engine.IsMissionStarted)
            {
                return ApiResponse.Fail("Misja jeszcze się nie rozpoczęła (oczekiwanie na kluczyk w Module 01).");
            }

            if (_engine.IsGameOver)
            {
                return ApiResponse.Fail("Gra jest zakończona.");
            }

            if (_engine.CurrentIncident != null && _engine.CurrentIncident.IsActive)
            {
                return ApiResponse.Fail("Awaria już trwa.");
            }

            if (_dispatcher == null)
            {
                return ApiResponse.Fail("Mostek HERALD nie jest podpięty.");
            }

            try
            {
                _dispatcher.Invoke(() =>    //zlecenie wywołania kolejnej awarii ze scenariusza
                {
                    _engine.TriggerNextIncident();
                });
            }
            catch (Exception ex)
            {
                return ApiResponse.Fail("Błąd wywołania awarii: " + ex.Message);
            }

            if (_engine.CurrentIncident == null || !_engine.CurrentIncident.IsActive)
            {
                return ApiResponse.Fail("Brak stacji do zagadki (OFFLINE albo 0% HP).");
            }

            AddGameLog("SILNIK", "Mistrz Gry wywołał kolejną awarię.");
            return ApiResponse.Success();
        }
    }

    public ApiResponse RepairIncident()
    {
        lock (_cmdLock)
        {   //sprawdzenie warunków czy w ogóle trwa awaria
            if (_engine == null || _engine.CurrentIncident == null || !_engine.CurrentIncident.IsActive)
            {
                return ApiResponse.Fail("Brak aktywnej awarii do naprawy.");
            }

            if (_dispatcher == null || _serial == null || _session == null)
            {
                return ApiResponse.Fail("Mostek HERALD nie jest podpięty.");
            }

            string targetStation = _engine.CurrentIncident.TargetStation;

            try
            {
                _dispatcher.Invoke(() =>    //dokonanie naprawy w wątku UI
                {
                    _engine.Resolve(targetStation);
                    _serial.SendCommand(targetStation, "RESET");
                    _session.SetModuleState(targetStation, "LOBBY");

                    AddGameLog("SILNIK", $"Mistrz Gry zdalnie naprawił awarię na {targetStation} (wysłano RESET).");
                });
            }
            catch (Exception ex)
            {
                return ApiResponse.Fail("Błąd naprawy awarii: " + ex.Message);
            }

            return ApiResponse.Success();
        }
    }

    public ApiResponse StartPreflight() //test komunikacji radiowej przed startem gry
    {   //sprawdzenie czy można przeprowadzić teraz test
        if (SessionPhase == HeraldSessionPhase.Mission
            || (_engine != null && _engine.IsMissionStarted)
            || (_engine != null && _engine.IsGameOver))
        {
            return ApiResponse.Fail("Test radia jest dostępny tylko przed startem misji.");
        }

        if (_serial == null || !_serial.IsConnected())
        {
            return ApiResponse.Fail("Brak USB Gateway — podepnij bramkę i spróbuj ponownie.");
        }

        lock (_logLock)
        {
            if (_preflightRunning)
            {
                return ApiResponse.Fail("Test radia już trwa.");
            }
            _preflightRunning = true;
        }

        AddGameLog("PREFLIGHT", "Start testu radia (PING/PONG).");

        SerialService serial = _serial;
        System.Threading.Tasks.Task.Run(() => RunPreflight(serial));    //uruchomienie procedury testowej
        return ApiResponse.Success();
    }

    private void RunPreflight(SerialService serial) //procedura testowa radia
    {   //wysyła serię pakietów PING do każdego z modułów, mierzy czasy odpowiedzi i oblicza wskaźnik jakości
        try
        {
            var runner = new PreFlightService(serial);
            List<PreflightReport> reports = runner.Run();

            lock (_logLock)
            {
                _preflightReports.Clear();
                _preflightReports.AddRange(reports);
            }

            AddGameLog("PREFLIGHT", "Koniec testu radia.");
            foreach (PreflightReport r in reports)
            {
                string hint = string.IsNullOrEmpty(r.Recommendation) ? "OK" : r.Recommendation;
                AddGameLog("PREFLIGHT", $"{r.ModuleId}: PDR {r.PdrPercent:0}% {r.Grade} — {hint}");
            }
        }
        catch (Exception ex)
        {
            AddGameLog("PREFLIGHT", "Błąd testu radia: " + ex.Message);
        }
        finally
        {
            lock (_logLock)
            {
                _preflightRunning = false;
            }
        }
    }

    public ApiResponse SubmitGmChat(string sender, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return ApiResponse.Fail("Treść wiadomości nie może być pusta.");
        }

        string fromName = (string.IsNullOrWhiteSpace(sender) ? SenderName : sender).Trim().ToUpperInvariant();

        AddChat(fromName, text.Trim());

        _session?.AppendBridgeChat(fromName, text.Trim());

        return ApiResponse.Success();
    }

    private bool CanChangeSerial()
    {
        if (SessionPhase == HeraldSessionPhase.Mission)
        {
            return false;
        }
        if (_engine != null && (_engine.IsMissionStarted || _engine.IsGameOver))
        {
            return false;
        }
        return true;
    }

    public ApiResponse DetectSerial()
    {
        if (!CanChangeSerial())
        {
            return ApiResponse.Fail("Nie zmieniaj portu COM w trakcie misji.");
        }
        if (_serial == null)
        {
            return ApiResponse.Fail("Mostek USB nie jest podpięty.");
        }

        string? error;
        string? port;
        try
        {
            port = _serial.DetectAndConnect(out error);
        }
        catch (Exception ex)
        {
            return ApiResponse.Fail("Błąd wykrywania: " + ex.Message);
        }

        if (port != null)
        {
            AddGameLog("USB", "Wykryto Gateway na " + port + ".");
            return ApiResponse.Success();
        }

        return ApiResponse.Fail(error ?? "Nie znaleziono Gateway.");
    }

    public ApiResponse ConnectSerial(string portName)
    {
        if (!CanChangeSerial())
        {
            return ApiResponse.Fail("Nie zmieniaj portu COM w trakcie misji.");
        }
        if (string.IsNullOrWhiteSpace(portName))
        {
            return ApiResponse.Fail("Nie wybrano portu COM.");
        }
        if (_serial == null)
        {
            return ApiResponse.Fail("Mostek USB nie jest podpięty.");
        }
        if (_serial.IsDetecting)
        {
            return ApiResponse.Fail("Wykrywanie Gateway już trwa.");
        }

        string trimmed = portName.Trim();
        bool ok = false;
        if (_dispatcher != null)
        {
            _dispatcher.Invoke(() =>
            {
                ok = _serial.Connect(trimmed);
            });
        }
        else
        {
            ok = _serial.Connect(trimmed);
        }

        if (!ok)
        {
            return ApiResponse.Fail("Nie udało się otworzyć portu " + trimmed + ".");
        }

        AddGameLog("USB", "Ręcznie połączono z " + trimmed + ".");
        return ApiResponse.Success();
    }
}
