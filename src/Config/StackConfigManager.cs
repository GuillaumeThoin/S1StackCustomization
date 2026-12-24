// File: src/Config/StackConfigManager.cs
// Purpose: Manages configuration loading and saving for stack limits
// Author: GTx

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MelonLoader;
using MelonLoader.Utils;

namespace S1StackCustomization.Config
{
	/// <summary>
	/// Static class responsible for managing the stack limit configuration.
	/// Handles loading, saving, and accessing custom stack limits from the UserData folder.
	/// </summary>
	public static class StackConfigManager
	{
		/// <summary>
		/// Name of the configuration file used to store stack limits.
		/// </summary>
		private const string ConfigFileName = "S1StackConfig.cfg";

		/// <summary>
		/// Path to the UserData directory where configuration files are stored.
		/// </summary>
		private static readonly string UserDataPath = MelonEnvironment.UserDataDirectory;

		/// <summary>
		/// Full path to the configuration file in the UserData directory.
		/// </summary>
		private static readonly string ConfigPath = Path.Combine(UserDataPath, ConfigFileName);

		/// <summary>
		/// Custom stack limits keyed by item ID.
		/// </summary>
		public static Dictionary<string, int> CustomStackLimits { get; set; } = new Dictionary<string, int>();

		/// <summary>
		/// Loads the configuration from the UserData directory.
		/// Creates an empty configuration file if none exists. Entries whose value is not
		/// positive are skipped with a warning, so the game default applies to those items.
		/// </summary>
		public static void LoadConfig()
		{
			try
			{
				Directory.CreateDirectory(UserDataPath);

				if (File.Exists(ConfigPath))
				{
					var configLines = File.ReadAllLines(ConfigPath);
					foreach (var line in configLines)
					{
						if (!string.IsNullOrWhiteSpace(line) && !line.StartsWith(";") && line.Contains("="))
						{
							var parts = line.Split(new char[] { '=' }, 2);
							if (parts.Length == 2)
							{
								var key = parts[0].Trim();
								var value = parts[1].Trim();
								if (int.TryParse(value, out int limit))
								{
									if (limit <= 0)
									{
										MelonLogger.Warning($"Skipping stack limit entry for '{key}': value {limit} is not positive; the game default will be used.");
										continue;
									}

									CustomStackLimits[key] = limit;
								}
							}
						}
					}
				}
				else
				{
					SaveConfig();
				}

				MelonLogger.Msg("Configuration loaded successfully.");
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"Error loading configuration: {ex.Message}");
				CustomStackLimits = new Dictionary<string, int>();
			}
		}

		/// <summary>
		/// Writes the current <see cref="CustomStackLimits"/> to the UserData configuration file.
		/// </summary>
		public static void SaveConfig()
		{
			try
			{
				Directory.CreateDirectory(UserDataPath);

				var sb = new StringBuilder();
				sb.AppendLine("[S1StackConfig]");

				foreach (var kvp in CustomStackLimits)
				{
					sb.AppendLine($"{kvp.Key} = {kvp.Value}");
				}

				File.WriteAllText(ConfigPath, sb.ToString());
				MelonLogger.Msg("Configuration saved successfully.");
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"Error saving configuration: {ex.Message}");
			}
		}

		/// <summary>
		/// Gets the custom stack limit for an item, falling back to the supplied default.
		/// </summary>
		/// <param name="itemId">The ID of the item to look up.</param>
		/// <param name="defaultValue">Value returned when the item has no custom limit.</param>
		/// <returns>The custom stack limit, or <paramref name="defaultValue"/> if none is defined.</returns>
		public static int GetStackLimit(string itemId, int defaultValue)
		{
			return CustomStackLimits.TryGetValue(itemId, out int limit) ? limit : defaultValue;
		}
	}
}