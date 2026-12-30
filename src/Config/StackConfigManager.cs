// File: src/Config/StackConfigManager.cs
// Purpose: Manages configuration loading and saving for stack limits
// Author: GTx

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MelonLoader;
using MelonLoader.Utils;
#if IL2CPP
using S1BaseItemDefinition = Il2CppScheduleOne.Core.Items.Framework.BaseItemDefinition;
using S1EItemCategory = Il2CppScheduleOne.Core.Items.Framework.EItemCategory;
using S1ItemDefinition = Il2CppScheduleOne.ItemFramework.ItemDefinition;
#elif MONO
using S1BaseItemDefinition = ScheduleOne.Core.Items.Framework.BaseItemDefinition;
using S1EItemCategory = ScheduleOne.Core.Items.Framework.EItemCategory;
using S1ItemDefinition = ScheduleOne.ItemFramework.ItemDefinition;
#endif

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
		/// Catalog snapshot of the discovered storable item definitions, keyed by item ID.
		/// Built once per session before any configured limit is applied, so the definitions
		/// remain the live game objects the editor mutates.
		/// </summary>
		private static readonly Dictionary<string, S1BaseItemDefinition> _catalogDefinitions = new Dictionary<string, S1BaseItemDefinition>();

		/// <summary>
		/// Game-default stack limits as shipped, keyed by item ID; captured during catalog
		/// construction before any custom limit is applied to the definitions.
		/// </summary>
		private static readonly Dictionary<string, int> _catalogDefaults = new Dictionary<string, int>();

		/// <summary>
		/// Catalog entries (item ID + display name + category) in discovery order, for editor enumeration.
		/// </summary>
		private static readonly List<CatalogEntry> _catalogEntries = new List<CatalogEntry>();

		/// <summary>
		/// Tracks whether the catalog has been built this session (once-per-session guarantee).
		/// </summary>
		private static bool _catalogBuilt;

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

		/// <summary>
		/// Number of storable items captured in the session catalog.
		/// </summary>
		public static int CatalogCount => _catalogDefinitions.Count;

		/// <summary>
		/// Read-only view of the catalog entries (item ID + display name + category) in discovery order.
		/// </summary>
		public static IReadOnlyList<CatalogEntry> CatalogEntries => _catalogEntries.AsReadOnly();

		/// <summary>
		/// Builds the session catalog snapshot from the discovered storable items. Must run
		/// before any configured stack limit is applied to the definitions, so the captured
		/// game defaults are the shipped values. Builds once per session; later calls are
		/// ignored with a warning.
		/// </summary>
		/// <remarks>
		/// The catalog is intentionally session-scoped and is not reset when "Main" unloads:
		/// the game's item registry is a <c>PersistentSingleton</c> whose item definitions
		/// survive scene changes, so the captured definitions and defaults stay valid across
		/// Menu→Main re-entry.
		/// </remarks>
		/// <param name="discoveredItems">The storable item definitions returned by discovery.</param>
		public static void BuildCatalog(List<S1ItemDefinition> discoveredItems)
		{
			if (_catalogBuilt)
			{
				MelonLogger.Warning("Item catalog was already built this session; ignoring the duplicate build request.");
				return;
			}

			_catalogBuilt = true;
			try
			{
				if (discoveredItems == null)
				{
					MelonLogger.Warning("BuildCatalog received a null item list; the catalog stays empty.");
					return;
				}

				int skippedCount = 0;
				foreach (var item in discoveredItems)
				{
					if (item == null)
					{
						skippedCount++;
						continue;
					}

					#if IL2CPP
					// Il2Cpp objects don't match managed 'is' checks reliably; test the Il2Cpp type directly.
					var baseItemDef = item.TryCast<S1BaseItemDefinition>();
					#elif MONO
					var baseItemDef = item as S1BaseItemDefinition;
					#endif
					if (baseItemDef == null)
					{
						skippedCount++;
						continue;
					}

					string itemId = baseItemDef.ID;
					if (string.IsNullOrEmpty(itemId))
					{
						skippedCount++;
						continue;
					}

					if (_catalogDefinitions.ContainsKey(itemId))
					{
						MelonLogger.Warning($"Duplicate item ID '{itemId}' in discovery results; keeping the first definition.");
						continue;
					}

					_catalogDefinitions[itemId] = baseItemDef;
					_catalogDefaults[itemId] = baseItemDef.StackLimit;
					_catalogEntries.Add(new CatalogEntry(itemId, string.IsNullOrEmpty(baseItemDef.Name) ? itemId : baseItemDef.Name, baseItemDef.Category));
				}

				if (skippedCount > 0)
				{
					MelonLogger.Warning($"Skipped {skippedCount} discovered item(s) while building the catalog (null, non-storable, or missing ID).");
				}

				MelonLogger.Msg($"Built item catalog with {_catalogDefinitions.Count} items.");
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"Error building the item catalog: {ex.Message}");
			}
		}

		/// <summary>
		/// Determines whether an item is present in the session catalog.
		/// </summary>
		/// <param name="itemId">The item ID to check.</param>
		/// <returns>True when the item is in the catalog.</returns>
		public static bool HasItem(string itemId)
		{
			return !string.IsNullOrEmpty(itemId) && _catalogDefinitions.ContainsKey(itemId);
		}

		/// <summary>
		/// Gets the game-default stack limit captured in the catalog for an item (the
		/// definition's StackLimit as shipped, before any custom limit was applied).
		/// </summary>
		/// <param name="itemId">The item ID to look up.</param>
		/// <param name="gameDefault">The captured game-default limit when the method returns true.</param>
		/// <returns>True when the item is in the catalog and a default was captured.</returns>
		public static bool TryGetGameDefault(string itemId, out int gameDefault)
		{
			gameDefault = 0;
			return !string.IsNullOrEmpty(itemId) && _catalogDefaults.TryGetValue(itemId, out gameDefault);
		}

		/// <summary>
		/// Sets a custom stack limit for an item: validates the value, updates the custom-limit
		/// table, applies it to the catalog definition immediately (live game effect), and saves
		/// the configuration.
		/// </summary>
		/// <param name="itemId">The item ID to update.</param>
		/// <param name="value">The new stack limit; must be at least 1.</param>
		/// <returns>True when the limit was applied and saved; false when the value or item ID was rejected.</returns>
		public static bool SetStackLimit(string itemId, int value)
		{
			if (value <= 0)
			{
				MelonLogger.Warning($"Skipping stack limit set for '{itemId}': value {value} is not positive; the minimum is 1.");
				return false;
			}

			if (string.IsNullOrEmpty(itemId) || !_catalogDefinitions.ContainsKey(itemId))
			{
				MelonLogger.Warning($"Skipping stack limit set for '{itemId}': the item is not in the discovery catalog.");
				return false;
			}

			S1BaseItemDefinition baseItemDef = _catalogDefinitions[itemId];
			CustomStackLimits[itemId] = value;
			baseItemDef.StackLimit = value;
			SaveConfig();
			return true;
		}

		/// <summary>
		/// Restores an item's stack limit to the game default captured in the catalog, updates
		/// the custom-limit table, and saves the configuration. The table entry is set to the
		/// game default (the cfg line remains) so the file shape stays stable.
		/// </summary>
		/// <param name="itemId">The item ID to reset.</param>
		/// <returns>True when the default was applied and saved; false when the item ID was rejected.</returns>
		public static bool ResetToDefault(string itemId)
		{
			if (string.IsNullOrEmpty(itemId)
				|| !_catalogDefinitions.ContainsKey(itemId)
				|| !_catalogDefaults.ContainsKey(itemId))
			{
				MelonLogger.Warning($"Skipping stack limit reset for '{itemId}': the item is not in the discovery catalog.");
				return false;
			}

			S1BaseItemDefinition baseItemDef = _catalogDefinitions[itemId];
			int gameDefault = _catalogDefaults[itemId];
			CustomStackLimits[itemId] = gameDefault;
			baseItemDef.StackLimit = gameDefault;
			SaveConfig();
			return true;
		}

		/// <summary>
		/// A stable catalog identity for a discovered storable item: the item ID used as the
		/// configuration key, the item's display name, and the item's game category.
		/// </summary>
		public readonly struct CatalogEntry
		{
			/// <summary>
			/// Initializes a catalog entry.
			/// </summary>
			/// <param name="itemId">The item ID (configuration key).</param>
			/// <param name="itemName">The item display name (falls back to the ID when the definition has no name).</param>
			/// <param name="category">The item's game category, captured from the definition; used for editor grouping.</param>
			public CatalogEntry(string itemId, string itemName, S1EItemCategory category)
			{
				ItemId = itemId;
				ItemName = itemName;
				Category = category;
			}

			/// <summary>
			/// The item ID used as the configuration key.
			/// </summary>
			public readonly string ItemId;

			/// <summary>
			/// The item display name.
			/// </summary>
			public readonly string ItemName;

			/// <summary>
			/// The item's game category (EItemCategory), captured from the definition; used for
			/// editor grouping. Never hardcode enum members: enumerate the values present in the
			/// catalog so the grouping stays correct across game versions that add categories.
			/// </summary>
			public readonly S1EItemCategory Category;
		}
	}
}