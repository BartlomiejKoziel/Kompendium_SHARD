using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using HERALD.Models;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace HERALD.Services;

// usługa integracji z botem Telegram (czat, alerty PUSH, sterowanie grą)
public class TelegramService
{
    private TelegramBotClient? _botClient;
    private CancellationTokenSource? _cts;
    private readonly HashSet<long> _registeredChatIds = new();
    private readonly object _chatsLock = new();
    private Dispatcher? _dispatcher;
    private IncidentEngine? _engine;
    private TruthwatcherService? _truthwatcher;
    private IHeraldSession? _session;

    public bool IsRunning => _botClient != null && _cts != null && !_cts.IsCancellationRequested;
    public string BotUsername { get; private set; } = "";
    public string SenderName { get; set; } = "MISTRZ GRY";

    private bool _isDispatchingFromTelegram;

    // fasada: wstrzyknięcie referencji do silnika gry, kontraktu sesji i panelu MG
    public void Attach(Dispatcher dispatcher, IncidentEngine engine, TruthwatcherService truthwatcher, IHeraldSession session)
    {
        _dispatcher = dispatcher;
        _engine = engine;
        _truthwatcher = truthwatcher;
        _session = session;

        // subskrypcja zdarzeń wybuchu i rozwiązania awarii
        if (_engine != null)
        {
            _engine.OnIncidentTriggered += (incident) =>
            {
                SendBroadcast($"Awaria: {incident.AlarmTitle}. Moduł: {incident.TargetStation}. Czas na naprawę: {incident.RemainingSeconds}s.");
            };

            _engine.OnIncidentResolved += (incident, hullLost, subLost) =>
            {
                SendBroadcast($"Awaria rozwiązana przez graczy. Moduł: {incident.TargetStation}. Straty: Kadłub −{hullLost} HP, {incident.TargetStation} −{subLost} HP.");
            };

            _engine.OnIncidentFailed += (incident, hullLost, subLost) =>
            {
                SendBroadcast($"Koniec czasu. Awaria nieopanowana. Moduł: {incident.TargetStation}. Straty: Kadłub −{hullLost} HP, {incident.TargetStation} −{subLost} HP.");
            };

            _engine.OnGameOver += (reason) =>
            {
                SendBroadcast($"Koniec misji. Powód: {reason}");
            };
        }

        // subskrypcja czatu z mostka / panelu MG
        if (_truthwatcher != null)
        {
            _truthwatcher.OnChatAdded += (from, text) =>
            {
                if (!_isDispatchingFromTelegram)
                {
                    SendBroadcast($"[{from}]: {text}");
                }
            };
        }
    }

    // uruchomienie klienta bota 
    public async Task StartAsync(string botToken, long defaultChatId = 0)
    {
        Stop();

        if (string.IsNullOrWhiteSpace(botToken))
        {
            return;
        }

        try
        {
            if (defaultChatId != 0)
            {
                lock (_chatsLock)
                {
                    _registeredChatIds.Add(defaultChatId);
                }
            }

            _botClient = new TelegramBotClient(botToken.Trim());
            _cts = new CancellationTokenSource();

            var me = await _botClient.GetMe(_cts.Token);
            BotUsername = me.Username ?? me.FirstName;

            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = null // odbieraj wszystkie wiadomości
            };

            _botClient.StartReceiving(
                updateHandler: HandleUpdateAsync,
                errorHandler: HandlePollingErrorAsync,
                receiverOptions: receiverOptions,
                cancellationToken: _cts.Token
            );

            _truthwatcher?.AddGameLog("TELEGRAM", $"Bot @{BotUsername} połączony.");
        }
        catch (Exception ex)
        {
            _truthwatcher?.AddGameLog("TELEGRAM", $"Błąd startu bota: {ex.Message}");
        }
    }

    // bezpieczne zatrzymanie bota
    public void Stop()
    {
        if (_cts != null)
        {
            _cts.Cancel();
            _cts.Dispose(); //wyczyszczenie zasobów
            _cts = null;
        }
        _botClient = null;
    }

    // wysłanie wiadomości broadcast do wszystkich zarejestrowanych czatów
    public void SendBroadcast(string text, long excludeChatId = 0)
    {
        if (_botClient == null) return;

        List<long> targets;
        lock (_chatsLock)
        {
            targets = new List<long>(_registeredChatIds);
        }

        if (targets.Count == 0) return;

        Task.Run(async () =>
        {
            foreach (long chatId in targets)
            {
                if (excludeChatId != 0 && chatId == excludeChatId) continue;

                try
                {
                    await _botClient.SendMessage(
                        chatId: chatId,
                        text: text,
                        cancellationToken: _cts?.Token ?? default
                    );
                }
                catch (Exception ex)
                {
                    _truthwatcher?.AddGameLog("TELEGRAM", $"Błąd wysyłki do {chatId}: {ex.Message}");
                }
            }
        });
    }

    // obsługa przychodzących wiadomości z telegrama
    private async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken ct)
    {
        if (update.Message == null || update.Message.Text == null)
        {
            return;
        }

        var message = update.Message;
        string text = message.Text;

        long chatId = message.Chat.Id;
        string sender = message.From?.FirstName ?? "Gracz";
        string trimmed = text.Trim();

        if (trimmed.StartsWith("/"))
        {
            await HandleCommandAsync(botClient, chatId, sender, trimmed, ct);
        }
        else
        {
            lock (_chatsLock)
            {
                _registeredChatIds.Add(chatId); //zapamiętanie czatu dla alertów
            }

            //przekazanie wiadomości z telegrama na pulpit HERALD i do panelu MG
            string displayName = string.IsNullOrWhiteSpace(SenderName) ? "CENTRALA" : SenderName.Trim().ToUpperInvariant();

            _isDispatchingFromTelegram = true;
            try
            {
                _dispatcher?.Invoke(() =>
                {
                    _truthwatcher?.AddChat(displayName, trimmed);
                    _session?.AppendBridgeChat(displayName, trimmed);
                });
            }
            finally
            {
                _isDispatchingFromTelegram = false;
            }

            // potwierdzenie dla nadawcy
            await botClient.SendMessage(
                chatId: chatId,
                text: "Przekazano do graczy.",
                cancellationToken: ct
            );

            //powiadomienie push do pozostałych zarejestrowanych czatów
            SendBroadcast($"[{displayName}]: {trimmed}", excludeChatId: chatId);
        }
    }

    // parsowanie i obsługa komend tekstowych
    private async Task HandleCommandAsync(ITelegramBotClient botClient, long chatId, string sender, string command, CancellationToken ct)
    {
        string cmd = command.Split(' ')[0].ToLowerInvariant();

        switch (cmd)
        {
            case "/start":
                lock (_chatsLock)
                {
                    _registeredChatIds.Add(chatId);
                }
                string startMsg = $"Nawiązano łączność z systemem SHARD.\nAktualny podpis: {SenderName}\n\n" +
                                  "Dostępne polecenia:\n" +
                                  "/stan - aktualny stan kadłuba i modułów\n" +
                                  "/awaria - wywołanie kolejnej awarii\n" +
                                  "/napraw - natychmiastowa naprawa trwającej awarii\n" +
                                  "/nazwa [NAZWA] - zmiana podpisu nadawcy\n" +
                                  "/stop - zatrzymanie powiadomień\n" +
                                  "/pomoc - lista poleceń\n\n" +
                                  "Zwykłe wiadomości są przekazywane do graczy.";
                await botClient.SendMessage(chatId, startMsg, cancellationToken: ct);
                break;

            case "/nazwa":
            case "/imie":
            case "/podpis":
                string[] nameParts = command.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                if (nameParts.Length > 1 && !string.IsNullOrWhiteSpace(nameParts[1]))
                {
                    string newName = nameParts[1].Trim().ToUpperInvariant();
                    SenderName = newName;
                    if (_truthwatcher != null)
                    {
                        _truthwatcher.SenderName = newName;
                    }
                    await botClient.SendMessage(chatId, $"Ustawiono podpis nadawcy: {newName}", cancellationToken: ct);
                }
                else
                {
                    await botClient.SendMessage(chatId, $"Aktualny podpis: {SenderName}.\nAby zmienić: /nazwa NOWA_NAZWA", cancellationToken: ct);
                }
                break;

            case "/stop":
                lock (_chatsLock)
                {
                    _registeredChatIds.Remove(chatId);
                }
                await botClient.SendMessage(chatId, "Zatrzymano powiadomienia. Wpisz /start, aby wznowić.", cancellationToken: ct);
                break;

            case "/pomoc":
                string help = $"Aktualny podpis: {SenderName}\n\n" +
                              "Dostępne polecenia:\n" +
                              "/stan - aktualny stan kadłuba i modułów\n" +
                              "/awaria - wywołanie kolejnej awarii\n" +
                              "/napraw - natychmiastowa naprawa trwającej awarii\n" +
                              "/nazwa [NAZWA] - zmiana podpisu nadawcy\n" +
                              "/stop - zatrzymanie powiadomień\n" +
                              "/pomoc - lista poleceń\n\n" +
                              "Zwykłe wiadomości są przekazywane do graczy.";
                await botClient.SendMessage(chatId, help, cancellationToken: ct);
                break;

            case "/stan":
                if (_engine == null)
                {   //wysyłka w tle
                    await botClient.SendMessage(chatId, "Silnik gry nie jest aktywny.", cancellationToken: ct);
                    return;
                }

                var sb = new StringBuilder();
                sb.AppendLine($"Stan kadłuba: {_engine.HullHp}%");
                sb.AppendLine("Podsystemy:");
                foreach (var kvp in _engine.StationHealth)
                {
                    sb.AppendLine($"• {kvp.Key}: {kvp.Value}%");
                }

                if (_engine.CurrentIncident != null && _engine.CurrentIncident.IsActive)
                {
                    sb.AppendLine($"\nAktualna awaria: {_engine.CurrentIncident.AlarmTitle}");
                    sb.AppendLine($"Moduł: {_engine.CurrentIncident.TargetStation}");
                    sb.AppendLine($"Czas: {_engine.CurrentIncident.RemainingSeconds}s");
                }
                else
                {
                    sb.AppendLine("\nBrak aktywnych awarii.");
                }

                await botClient.SendMessage(chatId, sb.ToString(), cancellationToken: ct);
                break;

            case "/awaria":
                if (_truthwatcher == null) return;
                var resInc = _truthwatcher.TriggerIncident();
                string incMsg = resInc.IsOK ? "Wywołano awarię." : $"Błąd: {resInc.Error}";
                await botClient.SendMessage(chatId, incMsg, cancellationToken: ct);
                break;

            case "/napraw":
                if (_truthwatcher == null) return;
                var resRep = _truthwatcher.RepairIncident();
                string repMsg = resRep.IsOK ? "Awaria naprawiona zdalnie." : $"Błąd: {resRep.Error}";
                await botClient.SendMessage(chatId, repMsg, cancellationToken: ct);
                break;

            default:
                await botClient.SendMessage(chatId, "Nieznane polecenie. Wpisz /pomoc, aby zobaczyć listę.", cancellationToken: ct);
                break;
        }
    }

    private Task HandlePollingErrorAsync(ITelegramBotClient botClient, Exception exception, CancellationToken ct)
    {
        _truthwatcher?.AddGameLog("TELEGRAM", $"Błąd połączenia: {exception.Message}");
        return Task.CompletedTask;
    }
}
