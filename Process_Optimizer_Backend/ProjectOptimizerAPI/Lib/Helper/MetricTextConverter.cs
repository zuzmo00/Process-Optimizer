using System.Collections.Frozen;
using System.Globalization;
using System.Text.RegularExpressions;
using ProjectOptimizerLib.Enum;

namespace ProjectOptimizerAPI.Lib.Helper
{
	public static partial class MetricTextConverter
	{
		private const int Decimals = 6;

		private static readonly FrozenDictionary<string, ETimeUnit> TimeUnitsBySuffix = new Dictionary<string, ETimeUnit>
		{
			["m"] = ETimeUnit.Minutes,
			["min"] = ETimeUnit.Minutes,
			["mins"] = ETimeUnit.Minutes,
			["minute"] = ETimeUnit.Minutes,
			["minutes"] = ETimeUnit.Minutes,
			["h"] = ETimeUnit.Hours,
			["hr"] = ETimeUnit.Hours,
			["hrs"] = ETimeUnit.Hours,
			["hour"] = ETimeUnit.Hours,
			["hours"] = ETimeUnit.Hours,
			["d"] = ETimeUnit.Days,
			["day"] = ETimeUnit.Days,
			["days"] = ETimeUnit.Days,
			["w"] = ETimeUnit.Weeks,
			["wk"] = ETimeUnit.Weeks,
			["wks"] = ETimeUnit.Weeks,
			["week"] = ETimeUnit.Weeks,
			["weeks"] = ETimeUnit.Weeks
		}.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

		private static readonly FrozenDictionary<ETimeUnit, decimal> MinutesPerUnit = new Dictionary<ETimeUnit, decimal>
		{
			[ETimeUnit.Minutes] = 1m,
			[ETimeUnit.Hours] = 60m,
			[ETimeUnit.Days] = 1440m,
			[ETimeUnit.Weeks] = 10080m
		}.ToFrozenDictionary();

		private static readonly FrozenDictionary<string, string> CurrencyCodesBySymbol = new Dictionary<string, string>
		{
			["$"] = "USD",
			["€"] = "EUR",
			["£"] = "GBP"
		}.ToFrozenDictionary(StringComparer.Ordinal);

		public static string? ToDuration(string? text, ETimeUnit timeUnit) => ConvertMetric(text, trimmed => TryConvertDuration(trimmed, timeUnit));

		public static string? ToCost(string? text, string currency) => ConvertMetric(text, trimmed => TryConvertCost(trimmed, currency));

		/// <summary>Returns null for blank text, plain numbers unchanged, the converted value if possible, otherwise the trimmed text.</summary>
		private static string? ConvertMetric(string? text, Func<string, string?> tryConvert)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				return null;
			}

			var trimmed = text.Trim();
			return decimal.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? trimmed : tryConvert(trimmed) ?? trimmed;
		}

		private static string? TryConvertDuration(string text, ETimeUnit timeUnit)
		{
			var match = DurationPattern().Match(text);
			if (!match.Success)
			{
				return null;
			}

			var values = match.Groups["value"].Captures;
			var units = match.Groups["unit"].Captures;
			var totalMinutes = 0m;
			for (var position = 0; position < values.Count; position++)
			{
				if (!TimeUnitsBySuffix.TryGetValue(units[position].Value, out var unit))
				{
					return null;
				}

				totalMinutes += ParseInvariant(values[position].Value) * MinutesPerUnit[unit];
			}

			return Format(totalMinutes / MinutesPerUnit[timeUnit]);
		}

		private static string? TryConvertCost(string text, string currency)
		{
			var match = CostPattern().Match(text);
			var prefix = match.Groups["prefix"].Value;
			var suffix = match.Groups["suffix"].Value;
			var hasSingleMarker = (prefix.Length > 0) != (suffix.Length > 0);
			return match.Success && hasSingleMarker && CurrencyCodeOf(prefix + suffix) == currency
				? Format(ParseInvariant(match.Groups["value"].Value))
				: null;
		}

		private static string CurrencyCodeOf(string marker) =>
			CurrencyCodesBySymbol.TryGetValue(marker, out var code) ? code : marker.ToUpperInvariant();

		private static decimal ParseInvariant(string value) => decimal.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

		private static string Format(decimal value) =>
			DecimalNormalizer.Normalize(Math.Round(value, Decimals, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);

		[GeneratedRegex(@"^(?:\s*(?<value>\d+(?:\.\d+)?)\s*(?<unit>[A-Za-z]+))+\s*$", RegexOptions.CultureInvariant)]
		private static partial Regex DurationPattern();

		[GeneratedRegex(@"^(?<prefix>[A-Za-z]{3}|[$€£])?\s*(?<value>\d+(?:\.\d+)?)\s*(?<suffix>[A-Za-z]{3}|[$€£])?$", RegexOptions.CultureInvariant)]
		private static partial Regex CostPattern();
	}
}
