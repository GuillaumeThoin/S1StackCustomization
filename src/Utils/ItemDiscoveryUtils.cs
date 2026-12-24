// File: src/Utils/ItemDiscoveryUtils.cs
// Purpose: Utility class for discovering storable items in the game registry
// Author: GTx

using System;
using System.Collections.Generic;
using MelonLoader;
#if IL2CPP
    using Il2CppScheduleOne.ItemFramework;
    using Il2CppScheduleOne.Core.Items.Framework;
    using Il2CppScheduleOne;
#elif MONO
	using ScheduleOne.ItemFramework;
	using ScheduleOne.Core.Items.Framework;
	using ScheduleOne;
#endif

namespace S1StackCustomization.Utils
{
	/// <summary>
	/// Static utility class for discovering storable items and creating the initial stack configuration.
	/// </summary>
	public static class ItemDiscoveryUtils
	{
		/// <summary>
		/// Discovers all storable items in the game registry.
		/// </summary>
		/// <returns>
		/// The storable item definitions found in the registry. Returns an empty list if the
		/// registry is unavailable or an error occurs.
		/// </returns>
		public static List<ItemDefinition> DiscoverStorableItems()
		{
			var storableItems = new List<ItemDefinition>();

			try
			{
				if (Registry.Instance == null)
				{
					MelonLogger.Warning("Registry.Instance is null - cannot discover items");
					return storableItems;
				}

				var allItems = Registry.Instance.GetAllItems();
				if (allItems == null)
				{
					MelonLogger.Warning("Registry.GetAllItems() returned null");
					return storableItems;
				}

				foreach (var item in allItems)
				{
					if (item == null) continue;

					#if IL2CPP
					// Il2Cpp objects don't match managed 'is' checks reliably; test the Il2Cpp type directly
					if (item.TryCast<StorableItemDefinition>() != null)
					#elif MONO
					if (item is StorableItemDefinition)
					#endif
					{
						storableItems.Add(item);
					}
				}

				MelonLogger.Msg($"Discovered {storableItems.Count} storable items");
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"Error discovering storable items: {ex.Message}");
			}

			return storableItems;
		}

		/// <summary>
		/// Creates the initial configuration from the supplied items, using each item's current
		/// stack limit as its default, then saves it.
		/// </summary>
		/// <param name="discoveredItems">Items returned by <see cref="DiscoverStorableItems"/>.</param>
		public static void CreateInitialConfig(List<ItemDefinition> discoveredItems)
		{
			try
			{
				var newConfig = new Dictionary<string, int>();

				foreach (var item in discoveredItems)
				{
					#if IL2CPP
					var baseItemDef = item.TryCast<BaseItemDefinition>();
					#elif MONO
					var baseItemDef = item as BaseItemDefinition;
					#endif
					if (baseItemDef == null) continue;

					newConfig[baseItemDef.ID] = baseItemDef.StackLimit;
				}

				if (newConfig.Count > 0)
				{
					Config.StackConfigManager.CustomStackLimits = newConfig;
					Config.StackConfigManager.SaveConfig();
					MelonLogger.Msg($"Created initial configuration for {newConfig.Count} items");
				}
				else
				{
					MelonLogger.Warning("No items found to create initial configuration");
				}
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"Error creating initial configuration: {ex.Message}");
			}
		}
	}
}