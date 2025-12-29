using System;
using System.Collections.Generic;
using System.Globalization;

namespace Continuity.Core
{
    public class CurrencyService
    {
        private static CurrencyService _instance;
        public static CurrencyService Instance => _instance ??= new CurrencyService();

        public Dictionary<string, CurrencyInfo> Currencies { get; }
        public string ActiveCurrencyCode { get; set; } = "USD";

        private CurrencyService()
        {
            Currencies = new Dictionary<string, CurrencyInfo>
            {
                { "USD", new CurrencyInfo { Code = "USD", Symbol = "$", ExchangeRate = 1.0m, CultureName = "en-US" } },
                { "EUR", new CurrencyInfo { Code = "EUR", Symbol = "€", ExchangeRate = 0.92m, CultureName = "de-DE" } },
                { "GBP", new CurrencyInfo { Code = "GBP", Symbol = "£", ExchangeRate = 0.79m, CultureName = "en-GB" } },
                { "JPY", new CurrencyInfo { Code = "JPY", Symbol = "¥", ExchangeRate = 149.50m, CultureName = "ja-JP" } },
                { "EGP", new CurrencyInfo { Code = "EGP", Symbol = "£", ExchangeRate = 50.0m, CultureName = "en-EG" } }
            };
        }

        private readonly string _cachePath = "last_rates.json";

        public string LastUpdated { get; private set; } = "Never";

        public void LoadStoredRates()
        {
            try
            {
                if (System.IO.File.Exists(_cachePath))
                {
                    string json = System.IO.File.ReadAllText(_cachePath);
                    dynamic data = Newtonsoft.Json.JsonConvert.DeserializeObject(json);

                    // Apply the saved rates to your dictionary
                    foreach (var rate in data.rates)
                    {
                        string code = rate.Name;
                        if (Currencies.ContainsKey(code))
                            Currencies[code].ExchangeRate = (decimal)rate.Value;
                    }
                    LastUpdated = data.timestamp;
                }
            }
            catch { /* Fallback to hardcoded defaults if file is corrupt */ }
        }

        public async Task RefreshExchangeRatesAsync()
        {
            try
            {
                using (var client = new System.Net.Http.HttpClient())
                {
                    string url = "https://open.er-api.com/v6/latest/USD";
                    var response = await client.GetStringAsync(url);
                    dynamic data = Newtonsoft.Json.JsonConvert.DeserializeObject(response);

                    if (data.result == "success")
                    {
                        // Update internal rates
                        Currencies["EGP"].ExchangeRate = (decimal)data.rates.EGP;
                        Currencies["EUR"].ExchangeRate = (decimal)data.rates.EUR;
                        Currencies["JPY"].ExchangeRate = (decimal)data.rates.JPY;
                        Currencies["GBP"].ExchangeRate = (decimal)data.rates.GBP;

                        // Create a save object with a timestamp
                        LastUpdated = DateTime.Now.ToString("g"); // e.g. "12/27/2025 2:05 PM"
                        var saveData = new { timestamp = LastUpdated, rates = data.rates };

                        // Save to local file so it's the new "default"
                        System.IO.File.WriteAllText(_cachePath, Newtonsoft.Json.JsonConvert.SerializeObject(saveData));
                    }
                }
            }
            catch { /* If offline, LoadStoredRates already handled the fallback */ }
        }


        public CurrencyInfo GetCurrentCurrency()
        {
            return Currencies["USD"]; // Default to USD
        }

        public CurrencyInfo GetCurrency(string code)
        {
            return Currencies.TryGetValue(code, out var currency) ? currency : Currencies["USD"];
        }

        public decimal ConvertFromUSD(decimal usdAmount, string targetCurrencyCode)
        {
            var targetCurrency = GetCurrency(targetCurrencyCode);
            return usdAmount * targetCurrency.ExchangeRate;
        }

        public string FormatCurrency(decimal amount, string currencyCode)
        {
            var currency = GetCurrency(currencyCode);

            var layoutCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
            var nfi = (System.Globalization.NumberFormatInfo)layoutCulture.NumberFormat.Clone();

            nfi.CurrencySymbol = currency.Symbol;

            // FIX: Force 0 decimal places for ALL currencies. 
            // Technical Debt is an estimate, not accounting. Cents are misleading.
            nfi.CurrencyDecimalDigits = 0;

            return amount.ToString("C", nfi);
        }
    }

    public class CurrencyInfo
    {
        public string Code { get; set; }
        public string Symbol { get; set; }
        public decimal ExchangeRate { get; set; }
        public string CultureName { get; set; }
    }
}
