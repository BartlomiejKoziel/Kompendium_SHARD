using System;
using System.Collections.Generic;
using System.Threading;
using HERALD.Models;

namespace HERALD.Services;

public class PreFlightService
{
    public static readonly string[] TrackedModules =
    {
        "MODULE_01_START", "MODULE_02_POTEN", "MODULE_03_SW", "MODULE_04_AI"
    };

    public const int EventsPerModule = 8;
    public const int MaxRetries = 4;
    public const int RetryTimeoutMs = 110;
    public const int PauseBetweenModulesMs = 80;
    public const int PauseBetweenEventsMs = 120;

    private readonly SerialService _serial;
    private readonly object _waitLock = new();
    private string _waitingModule = "";
    private ManualResetEventSlim _pongWait = new(false);

    public PreFlightService(SerialService serial)
    {
        _serial = serial;
    }

    public List<PreflightReport> Run()
    {
        // Rozgłoszenie DISCOVERY w celu natychmiastowej rejestracji peerów w Gateway
        _serial.SendCommand("ALL", "DISCOVERY", requireAck: false);
        Thread.Sleep(250);

        var samples = new Dictionary<string, List<PreflightSample>>();
        foreach (string id in TrackedModules)
        {
            samples[id] = new List<PreflightSample>();
        }

        _serial.OnMessageReceived += OnPongFrame;
        try
        {
            for (int ev = 0; ev < EventsPerModule; ev++)
            {
                foreach (string moduleId in TrackedModules)
                {
                    samples[moduleId].Add(PingOneEvent(moduleId));
                    Thread.Sleep(PauseBetweenModulesMs);
                }
                Thread.Sleep(PauseBetweenEventsMs);
            }
        }
        finally
        {
            _serial.OnMessageReceived -= OnPongFrame;
        }

        var reports = new List<PreflightReport>();
        foreach (string id in TrackedModules)
        {
            reports.Add(BuildReport(id, samples[id]));
        }
        return reports;
    }

    private void OnPongFrame(string moduleId, string payload)
    {
        if (payload != "PONG")
        {
            return;
        }

        lock (_waitLock)
        {
            if (moduleId == _waitingModule)
            {
                _pongWait.Set();
            }
        }
    }

    private PreflightSample PingOneEvent(string moduleId)
    {
        DateTime t0 = DateTime.UtcNow;
        bool delivered = false;
        int usedAttempt = 0;

        for (int attempt = 1; attempt <= MaxRetries; attempt++)
        {
            lock (_waitLock)
            {
                _waitingModule = moduleId;
                _pongWait.Reset();
            }

            _serial.SendCommand(moduleId, "PING", requireAck: false);

            if (_pongWait.Wait(RetryTimeoutMs))
            {
                delivered = true;
                usedAttempt = attempt;
                break;
            }
        }

        double rttMs = (DateTime.UtcNow - t0).TotalMilliseconds;
        return new PreflightSample
        {
            Success = delivered,
            Attempt = usedAttempt,
            RttMs = rttMs
        };
    }

    private static PreflightReport BuildReport(string moduleId, List<PreflightSample> samples)
    {
        var report = new PreflightReport
        {
            ModuleId = moduleId,
            EventsTotal = samples.Count,
            Attempts = new Dictionary<string, int>
            {
                { "1", 0 }, { "2", 0 }, { "3", 0 }, { "4", 0 }
            }
        };

        double rttSum = 0;
        double rttMax = 0;
        int ok = 0;

        foreach (PreflightSample s in samples)
        {
            if (!s.Success)
            {
                continue;
            }

            ok++;
            rttSum += s.RttMs;
            if (s.RttMs > rttMax)
            {
                rttMax = s.RttMs;
            }

            string key = s.Attempt.ToString();
            if (report.Attempts.ContainsKey(key))
            {
                report.Attempts[key]++;
            }
        }

        report.EventsOk = ok;
        report.PdrPercent = samples.Count == 0 ? 0 : (100.0 * ok / samples.Count);
        report.AvgRttMs = ok == 0 ? 0 : rttSum / ok;
        report.MaxRttMs = ok == 0 ? 0 : rttMax;

        if (ok == 0 || report.PdrPercent < 80)
        {
            report.Grade = "niestabilne";
        }
        else if (report.PdrPercent < 95)
        {
            report.Grade = "graniczne";
        }
        else
        {
            report.Grade = "stabilne";
        }

        report.Recommendation = BuildRecommendation(moduleId, report);
        return report;
    }

    private static string BuildRecommendation(string moduleId, PreflightReport report)
    {
        if (report.Grade == "stabilne")
        {
            return "";
        }

        string shortId = "??";
        if (moduleId.Contains("01")) shortId = "01";
        else if (moduleId.Contains("02")) shortId = "02";
        else if (moduleId.Contains("03")) shortId = "03";
        else if (moduleId.Contains("04")) shortId = "04";

        string label = report.Grade == "graniczne" ? "graniczny" : "niestabilny";
        return $"Moduł {shortId}: sygnał {label} ({report.PdrPercent:0}%). Przysuń skrzynkę w stronę Gateway, niech będzie prostej lini wzroku. Omijaj metal i ściany.";
    }

    private class PreflightSample
    {
        public bool Success;
        public int Attempt;
        public double RttMs;
    }
}
