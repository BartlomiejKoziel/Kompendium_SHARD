using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace HERALD.Services;

public class SerialService
{
    private SerialPort? _serialPort;
    private readonly StringBuilder _rxBuffer = new();
    private readonly object _lock = new();
    private readonly object _gatewayLogLock = new();
    private readonly string _gatewayLogPath;

    public SerialService()
    {
        _gatewayLogPath = ResolveGatewayLogPath();
    }

    private static string ResolveGatewayLogPath()
    {
        try
        {   //określenie ścieżki do pliku SHARD_gateway.log na pulpicie
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (!string.IsNullOrEmpty(desktop))
            {
                return Path.Combine(desktop, "SHARD_gateway.log");
            }
        }
        catch
        {
        }

        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SHARD_gateway.log");
    }

    private void LogGateway(string direction, string line)
    {
        try
        {
            string row = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + direction + " " + line + Environment.NewLine;
            lock (_gatewayLogLock)
            {
                File.AppendAllText(_gatewayLogPath, row, Encoding.UTF8);
            }
        }
        catch
        {
        }
    }

    private readonly Dictionary<string, CancellationTokenSource> _pendingAcks = new();
    private string _preferredPort = "";
    private int _preferredBaud = 115200;
    private bool _autoReconnect = true;

    private Timer? _usbWatchTimer;
    private int _usbWatchBusy;
    private int _detectBusy;
    private DateTime _lastRxUtc = DateTime.UtcNow;
    private bool _loggedReconnectWait;
    private string _openPortName = "";
    private string _lastPortSnapshot = "";

    public bool IsDetecting => Volatile.Read(ref _detectBusy) != 0;

    public event Action<string, string>? OnMessageReceived;
    public event Action<string>? OnLog;

    public static string[] GetAvailablePorts()
    {
        return SerialPort.GetPortNames();
    }

    public bool IsConnected()
    {
        try
        {
            return _serialPort != null && _serialPort.IsOpen;
        }
        catch
        {
            return false;
        }
    }
    public string ConnectedPortName => _openPortName;
    private void ClosePortQuiet()   //bezpieczne zamknięcie portu USB i anulowanie oczekujących ACK
    {
        foreach (var cts in _pendingAcks.Values)    //anulowanie oczekujących ACK
        {
            cts.Cancel();
        }
        _pendingAcks.Clear();

        if (_serialPort != null)
        {
            try
            {
                _serialPort.DataReceived -= OnDataReceived;
                _serialPort.ErrorReceived -= OnSerialError;
                if (_serialPort.IsOpen)
                {
                    _serialPort.Close();
                }
            }
            catch
            {
            }
            try
            {
                _serialPort.Dispose();
            }
            catch
            {
            }
            _serialPort = null;
        }

        _rxBuffer.Clear();
        _openPortName = "";
    }

    private void EnsureUsbWatch()  //sprawdzanie stanu portu USB w oddzielnym wątku
    {
        if (!_autoReconnect)
        {
            return;
        }
        if (_usbWatchTimer == null)
        {
            _usbWatchTimer = new Timer(_ => WatchUsb(), null, 1000, 1000);
        }
        else
        {
            _usbWatchTimer.Change(1000, 1000);
        }
    }

    private void StopUsbWatch() //zatrzymanie timera sprawdzającego port USB
    {
        _usbWatchTimer?.Change(Timeout.Infinite, Timeout.Infinite);
    }

    private void WatchUsb() //główna pętla sprawdzania portu USB i próba reconnectu
    {

        if (Interlocked.Exchange(ref _usbWatchBusy, 1) == 1)
        {
            return;
        }
        try
        {
            if (!_autoReconnect)
            {
                return;
            }
            if (Volatile.Read(ref _detectBusy) != 0)
            {
                return;
            }
            if (!ProbePortAlive())
            {
                TryReconnect();
            }
        }
        finally
        {
            Interlocked.Exchange(ref _usbWatchBusy, 0);
        }
    }

    private bool ProbePortAlive()  //sprawdzenie, czy port USB jest otwarty i działa poprawnie
    {
        lock (_lock)
        {
            if (_serialPort == null)
            {
                return false;
            }
            try
            {
                if (!_serialPort.IsOpen)
                {
                    MarkPortLost("ISOPEN_FALSE");
                    return false;
                }

                if (!string.IsNullOrEmpty(_openPortName) && !PortNameIsListed(_openPortName))
                {
                    MarkPortLost("COM_GONE");
                    return false;
                }

                _ = _serialPort.BytesToRead;

                if ((DateTime.UtcNow - _lastRxUtc).TotalMilliseconds >= 1500)
                {
                    _serialPort.WriteTimeout = 400;
                    _serialPort.Write("\n");
                }
                return true;
            }
            catch (Exception ex)
            {
                MarkPortLost("PROBE " + ex.GetType().Name);
                return false;
            }
        }
    }

    private static bool PortNameIsListed(string portName)   //sprawdzenie czy port USB jest na liście dostępnych portów
    {
        try
        {
            foreach (string name in SerialPort.GetPortNames())
            {
                if (name.Equals(portName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }
        catch
        {
        }
        return false;
    }

    private void MarkPortLost(string reason)   //oznaczanie portu jako utraconego
    {
        ClosePortQuiet();
        LogGateway("INFO", "PORT_LOST " + reason);
        OnLog?.Invoke("Utracono połączenie z bramką USB. Ponawiam łączenie…");
        _loggedReconnectWait = false;
    }

    private void TryReconnect()  //próba reconnectu
    {
        if (!_autoReconnect || IsConnected())
        {
            return;
        }

        string[] ports;
        try
        {
            ports = SerialPort.GetPortNames();
        }
        catch
        {
            return;
        }

        if (ports.Length == 0)
        {
            RememberPortSnapshot(ports);    //zapamiętanie portu
            return;
        }

        bool preferredPresent = false;
        if (!string.IsNullOrEmpty(_preferredPort))
        {
            foreach (string name in ports)
            {
                if (name.Equals(_preferredPort, StringComparison.OrdinalIgnoreCase))
                {
                    preferredPresent = true;
                    break;
                }
            }
        }

        if (preferredPresent)
        {
            if (OpenPort(_preferredPort, _preferredBaud, true))
            {
                _loggedReconnectWait = false;
                OnLog?.Invoke($"Bramka USB wróciła na porcie {_preferredPort}.");
            }
            else if (!_loggedReconnectWait)
            {
                _loggedReconnectWait = true;
                OnLog?.Invoke($"Czekam na bramkę USB ({_preferredPort})…");
            }
            RememberPortSnapshot(ports);
            return;
        }

        string nowSnap = JoinPortSnapshot(ports);
        if (nowSnap == _lastPortSnapshot)
        {
            return;
        }
        _lastPortSnapshot = nowSnap;

        string? found = FindGatewayPort();
        if (found != null && OpenPort(found, _preferredBaud, true))
        {
            _preferredPort = found;
            _loggedReconnectWait = false;
            OnLog?.Invoke($"Wykryto Gateway na porcie {found}.");
        }
        else if (!_loggedReconnectWait)
        {
            _loggedReconnectWait = true;
            OnLog?.Invoke("Czekam na bramkę USB…");
        }
    }

    private void OnSerialError(object sender, SerialErrorReceivedEventArgs e)  //obsługa błędów USB
    {
        SerialPort? dying = sender as SerialPort ?? _serialPort;
        ThreadPool.QueueUserWorkItem(_ => HandlePortLost(dying));   //zamknięcie portu w osobnym wątku żeby uniknąć zakleszczenia
    }

    private void HandlePortLost(SerialPort? expectedPort = null)    //potwierdzanie utraty połączenia
    {
        lock (_lock)
        {
            if (_serialPort == null)
            {
                return;
            }
            if (expectedPort != null && !ReferenceEquals(_serialPort, expectedPort))
            {
                return;
            }
            MarkPortLost("CALLBACK");
        }
    }

    public void Disconnect() //rozłączanie portu USB
    {
        _autoReconnect = false;
        StopUsbWatch();
        _usbWatchTimer?.Dispose();
        _usbWatchTimer = null;

        lock (_lock)
        {
            bool hadPort = _serialPort != null;
            ClosePortQuiet();
            if (hadPort)
            {
                LogGateway("INFO", "DISCONNECT");
                OnLog?.Invoke("Rozłączono port.");
            }
        }
    }

    private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
    {   //procedura co zrobić po odbiorze danych 
        lock (_lock)
        {
            if (_serialPort == null || !_serialPort.IsOpen) return; //czy port istnieje i jest otwarty

            try
            {
                string chunk = _serialPort.ReadExisting(); //pobranie danych do bufora
            _rxBuffer.Append(chunk);
            if (chunk.Length > 0)
            {
                _lastRxUtc = DateTime.UtcNow;
            }

            while (true)    //wycinanie lini tekstu
            {
                string content = _rxBuffer.ToString();
                int newlineIdx = content.IndexOf('\n');
                if (newlineIdx < 0) break;

                string line = content.Substring(0, newlineIdx).TrimEnd('\r').Trim();
                _rxBuffer.Remove(0, newlineIdx + 1);

                if (string.IsNullOrEmpty(line)) continue;

                LogGateway("RX", line);

                if (line.StartsWith("STATUS|")) //rozbicie ramki po |
                {
                    string[] parts = line.Split('|');
                    if (parts.Length >= 3)
                    {
                        string moduleId = parts[1].Trim();
                        string payload = parts[2].Trim();

                        if (payload.StartsWith("ACK:")) //obsługa potwierdzeń odbioru
                        {
                            string ackCommand = payload.Substring(4).Trim();
                            string ackKey = $"{moduleId}:{ackCommand}";

                            lock (_pendingAcks)
                            {
                                if (_pendingAcks.TryGetValue(ackKey, out var cts))
                                {
                                    cts.Cancel();
                                    _pendingAcks.Remove(ackKey);
                                }
                            }

                            OnLog?.Invoke($"✔ [ACK] Moduł {moduleId} potwierdził wykonanie '{ackCommand}'.");
                        }

                        OnMessageReceived?.Invoke(moduleId, payload);   //przekazanie danych do silnika gry
                    }
                }
                else if (line.StartsWith("[GATEWAY]"))
                {
                    OnLog?.Invoke(line); //wyświetlanie logów z gatewaya
                }
            }
            }
            catch (Exception) //zabezpieczenie przed nagłym zerwaniem kabla
            {
                SerialPort? dying = _serialPort;
                ThreadPool.QueueUserWorkItem(_ => HandlePortLost(dying)); //zamknięcie portu w osobnym wątku
            }
        }
    }

    public bool Connect(string portName, int baudRate = 115200)
    {
        _preferredPort = portName;
        _preferredBaud = baudRate;
        _autoReconnect = true;
        EnsureUsbWatch();
        return OpenPort(portName, baudRate, false);
    }

    private bool OpenPort(string portName, int baudRate, bool isReconnect)
    {
        lock (_lock)
        {
            ClosePortQuiet();

            try
            {
                _serialPort = new SerialPort(portName, baudRate)
                {
                    NewLine = "\n",
                    WriteTimeout = 500,
                    ReadTimeout = 500,
                    DtrEnable = true,
                    RtsEnable = false,
                    Encoding = Encoding.UTF8
                };
                _serialPort.DataReceived += OnDataReceived;
                _serialPort.ErrorReceived += OnSerialError;
                _serialPort.Open();

                try { _serialPort.DiscardInBuffer(); } catch { }
                try { _serialPort.DiscardOutBuffer(); } catch { }

                _openPortName = portName;
                _lastRxUtc = DateTime.UtcNow;
                RememberPortSnapshot();
                LogGateway("INFO", "CONNECT " + portName + " " + baudRate);
                if (!isReconnect)
                {
                    OnLog?.Invoke($"Połączono z portem {portName} ({baudRate} baud). Log USB: {_gatewayLogPath}");
                }
                EnsureUsbWatch();

                // Automatyczne odpytanie modułów po połączeniu
                Task.Run(async () =>
                {
                    await Task.Delay(250);
                    SendCommand("ALL", "DISCOVERY", requireAck: false);
                });

                return true;
            }
            catch (Exception ex)
            {
                ClosePortQuiet();
                LogGateway("INFO", "CONNECT_FAIL " + portName + " " + ex.Message);
                if (!isReconnect)
                {
                    OnLog?.Invoke($"BŁĄD: Nie udało się otworzyć portu {portName}: {ex.Message}");
                }
                EnsureUsbWatch();
                return false;
            }
        }
    }

    public bool SendCommand(string targetId, string command, bool requireAck = true, int maxRetries = 3, int timeoutMs = 1500)
    {
        if (!IsConnected() || _serialPort == null)
        {
            OnLog?.Invoke($"BŁĄD WYSYŁKI: Port nie jest połączony. Nie wysłano {targetId}:{command}");
            return false;
        }

        string frame = $"{targetId}:{command}";
        string ackKey = $"{targetId}:{command}";

        try
        {

            lock (_lock)
            {
                if (_serialPort == null || !_serialPort.IsOpen)
                {
                    throw new InvalidOperationException("Port nie jest otwarty.");
                }
                _serialPort.WriteLine(frame);
                LogGateway("TX", frame);
            }
            OnLog?.Invoke($"Wysłano -> {frame}");

            if (!requireAck || targetId == "ALL")
            {
                return true;
            }

            var cts = new CancellationTokenSource();
            lock (_pendingAcks)
            {
                if (_pendingAcks.TryGetValue(ackKey, out var oldCts))
                {
                    oldCts.Cancel();
                }
                _pendingAcks[ackKey] = cts;
            }

            Task.Run(async () =>
            {
                for (int attempt = 1; attempt <= maxRetries; attempt++)
                {
                    try
                    {
                        await Task.Delay(timeoutMs, cts.Token);
                    }
                    catch (TaskCanceledException)
                    {

                        return;
                    }

                    if (!cts.IsCancellationRequested && IsConnected() && _serialPort != null)
                    {
                        try
                        {
                            lock (_lock)
                            {
                                _serialPort.WriteLine(frame);
                                LogGateway("TX", frame);
                            }
                            OnLog?.Invoke($"[RETRY {attempt}/{maxRetries}] Ponawianie rozkazu -> {frame}...");
                        }
                        catch (Exception)
                        {
                            SerialPort? dying = _serialPort;
                            ThreadPool.QueueUserWorkItem(_ => HandlePortLost(dying));
                            break;
                        }
                    }
                }

                lock (_pendingAcks)
                {
                    if (_pendingAcks.ContainsKey(ackKey))
                    {
                        _pendingAcks.Remove(ackKey);
                        OnLog?.Invoke($"⚠ [BRAK ACK] Moduł {targetId} nie potwierdził rozkazu '{command}' po {maxRetries} próbach!");
                    }
                }
            });

            return true;
        }
        catch (Exception ex)
        {
            OnLog?.Invoke($"BŁĄD WYSYŁKI: {ex.Message}");
            SerialPort? dying = _serialPort;
            ThreadPool.QueueUserWorkItem(_ => HandlePortLost(dying));
            return false;
        }
    }

    private static string JoinPortSnapshot(string[] ports)
    {
        if (ports.Length == 0)
        {
            return "";
        }
        string[] copy = (string[])ports.Clone();
        Array.Sort(copy, StringComparer.OrdinalIgnoreCase);
        return string.Join("\n", copy);
    }

    private void RememberPortSnapshot(string[]? ports = null)
    {
        try
        {
            string[] list = ports ?? SerialPort.GetPortNames();
            _lastPortSnapshot = JoinPortSnapshot(list);
        }
        catch
        {
            _lastPortSnapshot = "";
        }
    }

    public static bool LineLooksLikeGateway(string line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return false;
        }
        if (line.StartsWith("STATUS|", StringComparison.Ordinal))
        {
            return true;
        }
        return line.Contains("[GATEWAY]", StringComparison.OrdinalIgnoreCase);
    }

    private static bool BufferLooksLikeGateway(string all)
    {
        if (string.IsNullOrEmpty(all))
        {
            return false;
        }
        if (all.Contains("[GATEWAY]", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return all.Contains("STATUS|", StringComparison.Ordinal);
    }

    public static bool PortLooksLikeGateway(string portName, int timeoutMs = 1400)
    {
        SerialPort? sp = null;
        try
        {
            sp = new SerialPort(portName, 115200)
            {
                NewLine = "\n",
                ReadTimeout = 200,
                WriteTimeout = 400,
                DtrEnable = true,
                RtsEnable = false,
                Encoding = Encoding.UTF8
            };
            sp.Open();
            Thread.Sleep(550);
            try { sp.DiscardInBuffer(); } catch { }

            var sb = new StringBuilder();
            void Slurp()
            {
                try
                {
                    string chunk = sp.ReadExisting();
                    if (!string.IsNullOrEmpty(chunk))
                    {
                        sb.Append(chunk);
                    }
                }
                catch
                {
                }
            }

            Slurp();
            if (BufferLooksLikeGateway(sb.ToString()))
            {
                return true;
            }

            try { sp.WriteLine("__SHARD__:PING"); } catch { }

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                Slurp();
                if (BufferLooksLikeGateway(sb.ToString()))
                {
                    return true;
                }
                Thread.Sleep(40);
            }
            return false;
        }
        catch
        {
            return false;
        }
        finally
        {
            try { sp?.Close(); } catch { }
            try { sp?.Dispose(); } catch { }
        }
    }

    public static string? FindGatewayPort(int perPortTimeoutMs = 1400)
    {
        string[] ports;
        try
        {
            ports = SerialPort.GetPortNames();
        }
        catch
        {
            return null;
        }
        if (ports.Length == 0)
        {
            return null;
        }

        string? found = null;
        var gate = new object();
        var tasks = new Task[ports.Length];
        for (int i = 0; i < ports.Length; i++)
        {
            string p = ports[i];
            tasks[i] = Task.Run(() =>
            {
                if (PortLooksLikeGateway(p, perPortTimeoutMs))
                {
                    lock (gate)
                    {
                        if (found == null)
                        {
                            found = p;
                        }
                    }
                }
            });
        }

        try
        {
            Task.WaitAll(tasks, perPortTimeoutMs + 2500);
        }
        catch
        {
        }
        return found;
    }

    public string? DetectAndConnect(out string error)
    {
        error = "";
        if (Interlocked.CompareExchange(ref _detectBusy, 1, 0) != 0)    //klucz atomowy - zapobiega jednoczesnemu wywoływaniu
        {
            error = "Wykrywanie Gateway już trwa.";
            return null;
        }

        try
        {
            lock (_lock)
            {
                ClosePortQuiet();
            }

            string? found = FindGatewayPort();
            string[] portsNow;
            try
            {
                portsNow = SerialPort.GetPortNames();
            }
            catch
            {
                portsNow = Array.Empty<string>();
            }
            RememberPortSnapshot(portsNow);

            if (found == null)
            {
                error = "Nie znaleziono Gateway. Wybierz COM ręcznie albo wepnij bramkę i kliknij Wykryj.";
                _autoReconnect = true;
                EnsureUsbWatch();
                return null;
            }

            if (Connect(found))
            {
                return found;
            }

            error = "Wykryto " + found + ", ale otwarcie portu się nie powiodło.";
            return null;
        }
        finally
        {
            Interlocked.Exchange(ref _detectBusy, 0);
        }
    }
}
