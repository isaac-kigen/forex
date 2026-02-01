using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class KnightProMultiSymbolV2 : Robot
    {
        [Parameter("Symbols CSV", DefaultValue = "EURUSD,GBPUSD,USDJPY,AUDUSD,USDCAD,USDCHF")]
        public string SymbolsCsv { get; set; }

        [Parameter("Account Id", DefaultValue = "ACC-001")]
        public string AccountId { get; set; }

        [Parameter("Trading Enabled (Local)", DefaultValue = true)]
        public bool TradingEnabledLocal { get; set; }

        [Parameter("Use Supabase", DefaultValue = false)]
        public bool UseSupabase { get; set; }

        [Parameter("Supabase URL", DefaultValue = "")]
        public string SupabaseUrl { get; set; }

        [Parameter("Supabase Bot Token", DefaultValue = "")]
        public string SupabaseBotToken { get; set; }

        [Parameter("Config Key", DefaultValue = "knightpro_v2")]
        public string ConfigKey { get; set; }

        [Parameter("Risk Per Trade", DefaultValue = 0.003)]
        public double RiskPerTrade { get; set; }

        [Parameter("Daily Stop Pct", DefaultValue = 0.03)]
        public double DailyStopPct { get; set; }

        [Parameter("Daily Stop Buffer", DefaultValue = 0.025)]
        public double DailyStopBufferPct { get; set; }

        [Parameter("Max DD Pct", DefaultValue = 0.08)]
        public double MaxDdpct { get; set; }

        [Parameter("Max DD Buffer", DefaultValue = 0.075)]
        public double MaxDDBufferPct { get; set; }

        [Parameter("Session Start Hour (Nairobi)", DefaultValue = 12)]
        public int SessionStartHour { get; set; }

        [Parameter("Session End Hour (Nairobi)", DefaultValue = 19)]
        public int SessionEndHour { get; set; }

        [Parameter("Cancel Pendings Hour (Nairobi)", DefaultValue = 20)]
        public int CancelPendingsHour { get; set; }

        [Parameter("EMA Fast", DefaultValue = 20)]
        public int EmaFast { get; set; }

        [Parameter("EMA Slow", DefaultValue = 50)]
        public int EmaSlow { get; set; }

        [Parameter("ATR Period", DefaultValue = 14)]
        public int AtrPeriod { get; set; }

        [Parameter("Donchian Lookback", DefaultValue = 20)]
        public int DonchianLookback { get; set; }

        [Parameter("Pullback Lookback Bars", DefaultValue = 10)]
        public int PullbackLookbackBars { get; set; }

        [Parameter("Donchian Buffer (ATR)", DefaultValue = 0.10)]
        public double DonchianBufferAtr { get; set; }

        [Parameter("Pullback Violation (ATR)", DefaultValue = 0.25)]
        public double PullbackViolationAtr { get; set; }

        [Parameter("Stop ATR Min", DefaultValue = 1.2)]
        public double StopAtrMin { get; set; }

        [Parameter("Stop ATR Base", DefaultValue = 1.0)]
        public double StopAtrBase { get; set; }

        [Parameter("Spread Buffer Mult", DefaultValue = 1.5)]
        public double SpreadBufferMult { get; set; }

        [Parameter("Take Profit R", DefaultValue = 2.5)]
        public double TakeProfitR { get; set; }

        [Parameter("BreakEven At R", DefaultValue = 1.0)]
        public double BreakEvenAtR { get; set; }

        [Parameter("Lock In R", DefaultValue = 0.1)]
        public double LockInR { get; set; }

        [Parameter("Pending Expiry Hours", DefaultValue = 6)]
        public int PendingExpiryHours { get; set; }

        [Parameter("Median Spread Lookback Hours", DefaultValue = 20)]
        public int MedianSpreadLookbackHours { get; set; }

        [Parameter("Spread Median Mult", DefaultValue = 1.8)]
        public double SpreadMedianMult { get; set; }

        [Parameter("Heartbeat Seconds", DefaultValue = 60)]
        public int HeartbeatSeconds { get; set; }

        [Parameter("SL/TP Confirm Retries", DefaultValue = 5)]
        public int SlTpConfirmRetries { get; set; }

        [Parameter("SL/TP Confirm Delay Ms", DefaultValue = 500)]
        public int SlTpConfirmDelayMs { get; set; }

        [Parameter("Bot Tag", DefaultValue = "KNP_V2")]
        public string BotTag { get; set; }

        [Parameter("Timer Seconds", DefaultValue = 2)]
        public int TimerSeconds { get; set; }

        private static readonly TimeSpan NairobiOffset = TimeSpan.FromHours(3);
        private readonly Dictionary<string, SymbolContext> _ctx = new Dictionary<string, SymbolContext>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<long, double> _positionRiskDist = new Dictionary<long, double>();
        private BotState _state = new BotState();
        private DateTime _lastHeartbeat = DateTime.MinValue;
        private DateTime _lastConfigFetch = DateTime.MinValue;
        private ConfigSnapshot _configSnapshot = new ConfigSnapshot();
        private HttpClient _http;

        private class SymbolContext
        {
            public Symbol Symbol;
            public Bars H1;
            public Bars H4;
            public ExponentialMovingAverage EmaFast;
            public ExponentialMovingAverage EmaSlow;
            public AverageTrueRange Atr;
            public ExponentialMovingAverage H4Ema200;
            public DateTime LastProcessedH1OpenTime = DateTime.MinValue;
            public readonly Queue<double> SpreadPipsSamples = new Queue<double>();
            public DateTime LastSpreadSampleH1OpenTime = DateTime.MinValue;
        }

        private class BotState
        {
            public string TradingDay = "";
            public double DayStartEquity = 0;
            public bool DayLocked = false;
            public double AccountStartBalance = 0;
            public bool AccountLocked = false;
        }

        private class ConfigSnapshot
        {
            public bool TradingEnabled = true;
            public Dictionary<string, double> SpreadFloors = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        }

        protected override void OnStart()
        {
            _http = new HttpClient();

            var symbols = SymbolsCsv.Split(',')
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (symbols.Count == 0)
                throw new Exception("No symbols provided.");

            foreach (var code in symbols)
            {
                var sym = Symbols.GetSymbol(code);
                if (sym == null)
                {
                    Print("Symbol not found: {0}", code);
                    continue;
                }

                var h1 = MarketData.GetBars(TimeFrame.Hour, sym.Name);
                var h4 = MarketData.GetBars(TimeFrame.Hour4, sym.Name);

                var ctx = new SymbolContext
                {
                    Symbol = sym,
                    H1 = h1,
                    H4 = h4,
                    EmaFast = Indicators.ExponentialMovingAverage(h1.ClosePrices, EmaFast),
                    EmaSlow = Indicators.ExponentialMovingAverage(h1.ClosePrices, EmaSlow),
                    Atr = Indicators.AverageTrueRange(h1, AtrPeriod, MovingAverageType.Exponential),
                    H4Ema200 = Indicators.ExponentialMovingAverage(h4.ClosePrices, 200)
                };

                _ctx[sym.Name] = ctx;
                Print("Initialized: {0}", sym.Name);
            }

            LoadState();
            EnsureTradingDayState();
            CancelAllBotPendings();

            Positions.Opened += OnPositionOpened;
            Positions.Closed += OnPositionClosed;

            Timer.Start(TimerSeconds);
        }

        protected override void OnStop()
        {
            SaveState();
            if (_http != null)
                _http.Dispose();
        }

        protected override void OnTimer()
        {
            EnsureTradingDayState();
            CancelPendingsAtCutoff();
            ManageAllOpenPositions();
            SendHeartbeatIfDue();
            RefreshConfigIfDue();

            foreach (var kv in _ctx)
                EvaluateIfNewH1Bar(kv.Value);
        }

        private void OnPositionOpened(PositionOpenedEventArgs e)
        {
            if (e.Position.Label != BotTag)
                return;

            double riskDist = e.Position.StopLoss.HasValue
                ? Math.Abs(e.Position.EntryPrice - e.Position.StopLoss.Value)
                : 0;

            if (riskDist > 0)
                _positionRiskDist[e.Position.Id] = riskDist;

            ConfirmSlTp(e.Position);
        }

        private void OnPositionClosed(PositionClosedEventArgs e)
        {
            if (e.Position.Label != BotTag)
                return;

            _positionRiskDist.Remove(e.Position.Id);
        }

        private DateTime NairobiNow()
        {
            return Server.Time.Add(NairobiOffset);
        }

        private void EnsureTradingDayState()
        {
            var today = NairobiNow().Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (_state.TradingDay != today)
            {
                _state.TradingDay = today;
                _state.DayStartEquity = Account.Equity;
                _state.DayLocked = false;
                SaveState();
            }

            if (_state.AccountStartBalance <= 0)
            {
                _state.AccountStartBalance = Account.Balance;
                SaveState();
            }

            var dayPnLPct = (_state.DayStartEquity > 0)
                ? (Account.Equity - _state.DayStartEquity) / _state.DayStartEquity
                : 0;

            if (dayPnLPct <= -DailyStopBufferPct && !_state.DayLocked)
            {
                _state.DayLocked = true;
                LogEvent("daily_lock", "warn", "Daily stop buffer reached", new { dayPnLPct });
                SaveState();
            }

            var overallPnLPct = (_state.AccountStartBalance > 0)
                ? (Account.Equity - _state.AccountStartBalance) / _state.AccountStartBalance
                : 0;

            if (overallPnLPct <= -MaxDDBufferPct && !_state.AccountLocked)
            {
                _state.AccountLocked = true;
                LogEvent("maxdd_lock", "error", "Max drawdown buffer reached", new { overallPnLPct });
                SaveState();
            }
        }

        private bool InEntrySession()
        {
            var t = NairobiNow();
            var hour = t.Hour;
            if (hour < SessionStartHour || hour >= SessionEndHour)
                return false;
            if (t.DayOfWeek == DayOfWeek.Friday && hour >= SessionEndHour)
                return false;
            return true;
        }

        private void EvaluateIfNewH1Bar(SymbolContext c)
        {
            if (c.H1.Count < 250 || c.H4.Count < 250)
                return;

            int lastClosed = c.H1.Count - 2;
            DateTime lastClosedOpenTime = c.H1.OpenTimes[lastClosed];
            if (lastClosedOpenTime == c.LastProcessedH1OpenTime)
                return;

            c.LastProcessedH1OpenTime = lastClosedOpenTime;
            SampleSpreadAtBarClose(c);

            if (!TradingEnabledLocal)
                return;

            if (UseSupabase && !_configSnapshot.TradingEnabled)
                return;

            if (!InEntrySession())
                return;

            if (_state.DayLocked || _state.AccountLocked)
                return;

            if (HasOpenPosition(c.Symbol) || HasBotPending(c.Symbol))
                return;

            double spreadPips = GetSpreadPips(c.Symbol);
            double median = GetMedianSpread(c);
            double floor = GetSpreadFloor(c.Symbol.Name);
            double allowed = Math.Max(median * SpreadMedianMult, floor);
            if (spreadPips > allowed)
                return;

            double close = c.H1.ClosePrices[lastClosed];
            double emaFast = c.EmaFast.Result[lastClosed];
            double emaSlow = c.EmaSlow.Result[lastClosed];
            double atr = c.Atr.Result[lastClosed];
            double h4Close = c.H4.ClosePrices[c.H4.Count - 2];
            double h4Ema200 = c.H4Ema200.Result[c.H4.Count - 2];

            bool longAllowed = emaFast > emaSlow && close > emaSlow && h4Close > h4Ema200;
            bool shortAllowed = emaFast < emaSlow && close < emaSlow && h4Close < h4Ema200;

            if (!longAllowed && !shortAllowed)
                return;

            if (longAllowed && !PullbackOkLong(c, lastClosed))
                longAllowed = false;

            if (shortAllowed && !PullbackOkShort(c, lastClosed))
                shortAllowed = false;

            if (!longAllowed && !shortAllowed)
                return;

            double donchianHigh = DonchianHigh(c, lastClosed, DonchianLookback);
            double donchianLow = DonchianLow(c, lastClosed, DonchianLookback);

            if (longAllowed)
            {
                double entry = donchianHigh + DonchianBufferAtr * atr;
                PlaceTrade(c, TradeType.Buy, entry, atr, spreadPips);
            }
            else if (shortAllowed)
            {
                double entry = donchianLow - DonchianBufferAtr * atr;
                PlaceTrade(c, TradeType.Sell, entry, atr, spreadPips);
            }
        }

        private bool PullbackOkLong(SymbolContext c, int lastClosed)
        {
            int start = Math.Max(0, lastClosed - PullbackLookbackBars + 1);
            bool touchedEma20 = false;

            for (int i = start; i <= lastClosed; i++)
            {
                double low = c.H1.LowPrices[i];
                double ema20 = c.EmaFast.Result[i];
                double ema50 = c.EmaSlow.Result[i];
                double atr = c.Atr.Result[i];
                double close = c.H1.ClosePrices[i];

                if (low <= ema20) touchedEma20 = true;
                if (close < (ema50 - PullbackViolationAtr * atr)) return false;
            }
            return touchedEma20;
        }

        private bool PullbackOkShort(SymbolContext c, int lastClosed)
        {
            int start = Math.Max(0, lastClosed - PullbackLookbackBars + 1);
            bool touchedEma20 = false;

            for (int i = start; i <= lastClosed; i++)
            {
                double high = c.H1.HighPrices[i];
                double ema20 = c.EmaFast.Result[i];
                double ema50 = c.EmaSlow.Result[i];
                double atr = c.Atr.Result[i];
                double close = c.H1.ClosePrices[i];

                if (high >= ema20) touchedEma20 = true;
                if (close > (ema50 + PullbackViolationAtr * atr)) return false;
            }
            return touchedEma20;
        }

        private double DonchianHigh(SymbolContext c, int lastClosed, int lookback)
        {
            int start = Math.Max(0, lastClosed - lookback + 1);
            double max = double.MinValue;
            for (int i = start; i <= lastClosed; i++)
                max = Math.Max(max, c.H1.HighPrices[i]);
            return max;
        }

        private double DonchianLow(SymbolContext c, int lastClosed, int lookback)
        {
            int start = Math.Max(0, lastClosed - lookback + 1);
            double min = double.MaxValue;
            for (int i = start; i <= lastClosed; i++)
                min = Math.Min(min, c.H1.LowPrices[i]);
            return min;
        }

        private void PlaceTrade(SymbolContext c, TradeType side, double entryPrice, double atr, double spreadPips)
        {
            double spreadBufferPrice = (spreadPips * c.Symbol.PipSize) * SpreadBufferMult;
            double stopDist = Math.Max(StopAtrMin * atr, StopAtrBase * atr + spreadBufferPrice);

            double sl = side == TradeType.Buy ? entryPrice - stopDist : entryPrice + stopDist;
            double tp = side == TradeType.Buy ? entryPrice + TakeProfitR * stopDist : entryPrice - TakeProfitR * stopDist;

            double riskMoney = Account.Equity * RiskPerTrade;
            double stopPips = stopDist / c.Symbol.PipSize;

            long volume = CalcVolumeInUnits(c.Symbol, riskMoney, stopPips);
            if (volume <= 0)
                return;

            DateTime expiry = Server.Time.AddHours(PendingExpiryHours);
            string label = BotTag;

            var result = PlaceStopOrder(side, c.Symbol.Name, volume, entryPrice, label, sl, tp, expiry);
            if (!result.IsSuccessful)
            {
                Print("{0}: order failed: {1}", c.Symbol.Name, result.Error);
                LogEvent("order_reject", "error", result.Error.ToString(), new { symbol = c.Symbol.Name });
            }
            else
            {
                LogSignal(new
                {
                    account_id = AccountId,
                    symbol = c.Symbol.Name,
                    direction = side == TradeType.Buy ? "long" : "short",
                    passed_trend = true,
                    passed_pullback = true,
                    passed_spread = true,
                    passed_risk = true,
                    passed_session = true,
                    atr,
                    spread = spreadPips,
                    median_spread = GetMedianSpread(c),
                    entry = entryPrice,
                    sl,
                    tp,
                    volume,
                    reason_code = "OK_PLACED"
                });
            }
        }

        private long CalcVolumeInUnits(Symbol symbol, double riskMoney, double stopPips)
        {
            double pipValuePerLot = symbol.PipValue;
            if (pipValuePerLot <= 0 || stopPips <= 0) return 0;
            double lots = riskMoney / (stopPips * pipValuePerLot);
            if (lots <= 0) return 0;
            long units = symbol.QuantityToVolumeInUnits(lots);
            units = symbol.NormalizeVolumeInUnits(units, RoundingMode.Down);
            if (units < symbol.VolumeInUnitsMin) return 0;
            return units;
        }

        private void ManageAllOpenPositions()
        {
            foreach (var p in Positions)
            {
                if (p.Label != BotTag)
                    continue;

                if (!_ctx.TryGetValue(p.SymbolName, out var c))
                    continue;

                double entry = p.EntryPrice;
                double riskDist = _positionRiskDist.ContainsKey(p.Id)
                    ? _positionRiskDist[p.Id]
                    : (p.StopLoss.HasValue ? Math.Abs(entry - p.StopLoss.Value) : 0);

                if (riskDist <= 0) continue;

                double priceNow = p.TradeType == TradeType.Buy ? c.Symbol.Bid : c.Symbol.Ask;
                double profitDist = p.TradeType == TradeType.Buy ? (priceNow - entry) : (entry - priceNow);
                double r = profitDist / riskDist;

                if (r >= BreakEvenAtR)
                {
                    double newSl = p.TradeType == TradeType.Buy
                        ? entry + LockInR * riskDist
                        : entry - LockInR * riskDist;

                    if (p.StopLoss.HasValue)
                    {
                        bool improve = p.TradeType == TradeType.Buy ? newSl > p.StopLoss.Value : newSl < p.StopLoss.Value;
                        if (improve)
                            ModifyPosition(p, newSl, p.TakeProfit);
                    }
                }

                if (!p.StopLoss.HasValue || !p.TakeProfit.HasValue)
                    ConfirmSlTp(p);
            }
        }

        private void ConfirmSlTp(Position p)
        {
            if (!_ctx.TryGetValue(p.SymbolName, out var c))
                return;

            double entry = p.EntryPrice;
            double riskDist = p.StopLoss.HasValue
                ? Math.Abs(entry - p.StopLoss.Value)
                : 0;

            if (riskDist <= 0)
                return;

            double sl = p.TradeType == TradeType.Buy ? entry - riskDist : entry + riskDist;
            double tp = p.TradeType == TradeType.Buy ? entry + TakeProfitR * riskDist : entry - TakeProfitR * riskDist;

            for (int i = 0; i < SlTpConfirmRetries; i++)
            {
                var result = ModifyPosition(p, sl, tp);
                if (result.IsSuccessful)
                    return;
                Sleep(SlTpConfirmDelayMs);
            }

            LogEvent("sltp_missing", "error", "SL/TP missing after retries. Closing position.", new { positionId = p.Id });
            ClosePosition(p);
        }

        private void CancelPendingsAtCutoff()
        {
            var now = NairobiNow();
            if (now.Hour != CancelPendingsHour) return;

            foreach (var po in PendingOrders)
            {
                if (po.Label == BotTag)
                    CancelPendingOrder(po);
            }
        }

        private void CancelAllBotPendings()
        {
            foreach (var po in PendingOrders)
            {
                if (po.Label == BotTag)
                    CancelPendingOrder(po);
            }
        }

        private bool HasOpenPosition(Symbol sym)
            => Positions.Any(p => p.SymbolName == sym.Name && p.Label == BotTag);

        private bool HasBotPending(Symbol sym)
            => PendingOrders.Any(o => o.SymbolName == sym.Name && o.Label == BotTag);

        private void SampleSpreadAtBarClose(SymbolContext c)
        {
            int lastClosed = c.H1.Count - 2;
            DateTime openTime = c.H1.OpenTimes[lastClosed];
            if (openTime == c.LastSpreadSampleH1OpenTime) return;

            c.LastSpreadSampleH1OpenTime = openTime;

            double spreadPips = GetSpreadPips(c.Symbol);
            c.SpreadPipsSamples.Enqueue(spreadPips);
            while (c.SpreadPipsSamples.Count > MedianSpreadLookbackHours)
                c.SpreadPipsSamples.Dequeue();
        }

        private double GetMedianSpread(SymbolContext c)
        {
            if (c.SpreadPipsSamples.Count == 0)
                return GetSpreadPips(c.Symbol);

            var sorted = c.SpreadPipsSamples.OrderBy(x => x).ToArray();
            int n = sorted.Length;
            if (n % 2 == 1) return sorted[n / 2];
            return 0.5 * (sorted[(n / 2) - 1] + sorted[n / 2]);
        }

        private double GetSpreadPips(Symbol sym)
            => (sym.Ask - sym.Bid) / sym.PipSize;

        private double GetSpreadFloor(string symbolName)
        {
            if (_configSnapshot.SpreadFloors.TryGetValue(symbolName, out var floor))
                return floor;

            switch (symbolName.ToUpperInvariant())
            {
                case "EURUSD": return 1.2;
                case "USDJPY": return 1.5;
                case "GBPUSD": return 2.0;
                case "AUDUSD": return 1.8;
                case "USDCAD": return 2.0;
                case "USDCHF": return 2.0;
                default: return 2.0;
            }
        }

        private void SendHeartbeatIfDue()
        {
            if (!UseSupabase) return;

            var now = Server.Time;
            if ((now - _lastHeartbeat).TotalSeconds < HeartbeatSeconds)
                return;

            _lastHeartbeat = now;
            var payload = new
            {
                account_id = AccountId,
                equity = Account.Equity,
                balance = Account.Balance,
                status = _state.AccountLocked ? "locked" : (_state.DayLocked ? "daily_locked" : "active"),
                message = "heartbeat"
            };

            PostJson("/bot-api/heartbeat", payload);
        }

        private void LogEvent(string eventType, string level, string message, object data)
        {
            if (!UseSupabase) return;
            var payload = new
            {
                account_id = AccountId,
                event_type = eventType,
                level,
                message,
                data
            };
            PostJson("/bot-api/event", payload);
        }

        private void LogSignal(object payload)
        {
            if (!UseSupabase) return;
            PostJson("/bot-api/signal", payload);
        }

        private void RefreshConfigIfDue()
        {
            if (!UseSupabase) return;

            var now = Server.Time;
            if ((now - _lastConfigFetch).TotalSeconds < 60)
                return;

            _lastConfigFetch = now;
            var payload = new { account_id = AccountId, config_key = ConfigKey };
            var response = PostJson("/bot-api/config", payload);
            if (response == null) return;

            try
            {
                var doc = JsonDocument.Parse(response);
                if (!doc.RootElement.TryGetProperty("config", out var cfg))
                    return;

                if (cfg.TryGetProperty("data", out var data))
                {
                    if (data.TryGetProperty("trading_enabled", out var tradingEnabled))
                        _configSnapshot.TradingEnabled = tradingEnabled.GetBoolean();

                    if (data.TryGetProperty("spread_floors", out var spreadFloors))
                    {
                        var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                        foreach (var prop in spreadFloors.EnumerateObject())
                            map[prop.Name] = prop.Value.GetDouble();
                        _configSnapshot.SpreadFloors = map;
                    }
                }
            }
            catch
            {
                // ignore parse errors
            }
        }

        private string PostJson(string path, object payload)
        {
            if (string.IsNullOrWhiteSpace(SupabaseUrl) || string.IsNullOrWhiteSpace(SupabaseBotToken))
                return null;

            try
            {
                var json = JsonSerializer.Serialize(payload);
                var req = new HttpRequestMessage(HttpMethod.Post, SupabaseUrl.TrimEnd('/') + path);
                req.Headers.Add("Authorization", "Bearer " + SupabaseBotToken);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
                var resp = _http.SendAsync(req).Result;
                if (!resp.IsSuccessStatusCode)
                    return null;
                return resp.Content.ReadAsStringAsync().Result;
            }
            catch
            {
                return null;
            }
        }

        private string GetStatePath()
        {
            var basePath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var dir = Path.Combine(basePath, "KnightProBot");
            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            return Path.Combine(dir, $"state_{AccountId}.json");
        }

        private void LoadState()
        {
            try
            {
                var path = GetStatePath();
                if (!File.Exists(path))
                    return;
                var json = File.ReadAllText(path);
                _state = JsonSerializer.Deserialize<BotState>(json) ?? new BotState();
            }
            catch
            {
                _state = new BotState();
            }
        }

        private void SaveState()
        {
            try
            {
                var path = GetStatePath();
                var json = JsonSerializer.Serialize(_state);
                File.WriteAllText(path, json);
            }
            catch
            {
                // ignore
            }
        }
    }
}
