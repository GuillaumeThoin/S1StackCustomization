// File: src/S1StackCustomization.cs
// Purpose: Main mod class for stack customization functionality
// Author: GTx

using System;
using System.Collections.Generic;
using MelonLoader;
#if IL2CPP
    using Il2CppScheduleOne.ItemFramework;
    using Il2CppScheduleOne.Core.Items.Framework;
#elif MONO
	using ScheduleOne.ItemFramework;
	using ScheduleOne.Core.Items.Framework;
#endif

[assembly: MelonInfo(typeof(S1StackCustomization.S1StackCustomization), "S1StackCustomization", "1.1.0", "GTx")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace S1StackCustomization
{
	/// <summary>
	/// Main <see cref="MelonMod"/> entry point for the Stack Customization mod.
	/// Loads the stack configuration and applies custom stack limits once the
	/// "Main" scene has initialized.
	/// </summary>
	/// <remarks>
	/// Limits are applied only once per session, guarded by an internal flag.
	/// Both the Mono and Il2Cpp builds share this class; the game-type
	/// namespaces are selected at compile time.
	/// </remarks>
	public class S1StackCustomization : MelonMod
	{
		/// <summary>
		/// Tracks whether the configuration file has been loaded this session.
		/// </summary>
		private bool _configLoaded;

		/// <summary>
		/// Tracks whether stack limits have been applied this session.
		/// </summary>
		private bool _limitsApplied;

		/// <summary>
		/// Called by MelonLoader when a scene finishes initializing.
		/// Loads configuration and applies stack limits when the "Main" scene is entered.
		/// </summary>
		/// <param name="buildIndex">Build index of the initialized scene.</param>
		/// <param name="sceneName">Name of the initialized scene. Only "Main" is handled.</param>
		public override void OnSceneWasInitialized(int buildIndex, string sceneName)
		{
			if (sceneName != "Main") return;

			if (!_configLoaded)
			{
				try
				{
					Config.StackConfigManager.LoadConfig();
					_configLoaded = true;
					MelonLogger.Msg("S1StackCustomization configuration loaded.");
				}
				catch (Exception ex)
				{
					MelonLogger.Error($"Error loading configuration: {ex.Message}");
				}
			}

			if (!_limitsApplied)
			{
				DiscoverAndApplyStackLimits();
				_limitsApplied = true;
			}

			Phone.PhoneAppInjector.BeginInjection();
		}

		/// <summary>
		/// Called by MelonLoader when a scene is unloaded.
		/// Resets the phone app injection state when the "Main" scene unloads so that
		/// re-entering "Main" injects the Stacks app exactly once and never duplicates icons.
		/// </summary>
		/// <remarks>
		/// The config catalog is deliberately not reset here: the game's item registry is a
		/// PersistentSingleton whose item definitions survive scene changes, so the once-per-session
		/// catalog snapshot stays valid across Menu→Main re-entry.
		/// </remarks>
		/// <param name="buildIndex">Build index of the unloaded scene.</param>
		/// <param name="sceneName">Name of the unloaded scene. Only "Main" is handled.</param>
		public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
		{
			if (sceneName != "Main") return;

			Phone.PhoneAppInjector.ResetForSceneUnload();
		}

		/// <summary>
		/// Discovers all storable items, creates the initial configuration if none exists,
		/// and applies the configured stack limits.
		/// </summary>
		/// <remarks>
		/// Discovery runs exactly once here. The resulting list is passed to
		/// <see cref="Utils.ItemDiscoveryUtils.CreateInitialConfig"/> so it is not scanned twice,
		/// and to <see cref="Config.StackConfigManager.BuildCatalog"/> so the catalog snapshot
		/// (IDs, names, shipped game defaults) is captured before any limit mutation.
		/// </remarks>
		private void DiscoverAndApplyStackLimits()
		{
			try
			{
				var discoveredItems = Utils.ItemDiscoveryUtils.DiscoverStorableItems();

				if (discoveredItems.Count == 0)
				{
					MelonLogger.Msg("No storable items found for stack limit modification.");
					return;
				}

				// Capture the catalog snapshot before any configured limit mutates the definitions.
				Config.StackConfigManager.BuildCatalog(discoveredItems);

				if (Config.StackConfigManager.CustomStackLimits.Count == 0)
				{
					Utils.ItemDiscoveryUtils.CreateInitialConfig(discoveredItems);
				}

				ApplyStackLimitsToItems(discoveredItems);
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"Error discovering and applying stack limits: {ex.Message}");
			}
		}

		/// <summary>
		/// Applies the configured stack limit to each item whose current limit differs from the config.
		/// </summary>
		/// <param name="items">Storable item definitions to modify.</param>
		private void ApplyStackLimitsToItems(List<ItemDefinition> items)
		{
			try
			{
				int modifiedCount = 0;

				foreach (var item in items)
				{
					#if IL2CPP
					var baseItemDef = item.TryCast<BaseItemDefinition>();
					#elif MONO
					var baseItemDef = item as BaseItemDefinition;
					#endif
					if (baseItemDef == null) continue;

					int customLimit = Config.StackConfigManager.GetStackLimit(baseItemDef.ID, baseItemDef.StackLimit);

					if (customLimit != baseItemDef.StackLimit)
					{
						baseItemDef.StackLimit = customLimit;
						modifiedCount++;
					}
				}

				MelonLogger.Msg($"Applied custom stack limits to {modifiedCount} items");
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"Error applying stack limits to items: {ex.Message}");
			}
		}
	}
}