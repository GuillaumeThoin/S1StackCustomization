// File: src/Phone/PhoneAppInjector.cs
// Purpose: Polling-based injection of the Stacks phone app icon into the in-game phone home screen
// Author: GTx

#nullable enable

using System;
using System.Collections;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
#if IL2CPP
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI.Phone;
using S1Phone = Il2CppScheduleOne.UI.Phone.Phone;
using S1TmpFontAsset = Il2CppTMPro.TMP_FontAsset;
using S1TmpTextComponent = Il2CppTMPro.TextMeshProUGUI;
#elif MONO
using ScheduleOne;
using ScheduleOne.DevUtilities;
using ScheduleOne.UI.Phone;
using S1Phone = ScheduleOne.UI.Phone.Phone;
using S1TmpFontAsset = TMPro.TMP_FontAsset;
using S1TmpTextComponent = TMPro.TextMeshProUGUI;
#endif

namespace S1StackCustomization.Phone
{
	/// <summary>
	/// Injects the "Stacks" phone app into the in-game phone UI without patching the game.
	/// Waits (bounded) for the phone UI singletons after the "Main" scene initializes, locates the
	/// real app-icon container, clones an existing game icon, and re-wires it to open
	/// <see cref="StackConfigApp"/>. All work happens on the Unity main thread via
	/// <see cref="MelonCoroutines"/>.
	/// </summary>
	/// <remarks>
	/// Uses only public game APIs (no Harmony, no reflection into protected members). The clone is
	/// renamed deterministically so re-entry can never produce duplicate icons, and
	/// <see cref="ResetForSceneUnload"/> clears all static state when "Main" unloads.
	/// </remarks>
	public static class PhoneAppInjector
	{
		/// <summary>
		/// Name of the phone home-screen icon container searched for in the hierarchy.
		/// </summary>
		private const string ContainerName = "AppIcons";

		/// <summary>
		/// Deterministic name given to the cloned app icon GameObject.
		/// </summary>
		private const string IconObjectName = "S1Stacks_AppIcon";

		/// <summary>
		/// Text shown under the cloned app icon.
		/// </summary>
		private const string IconLabel = "Stacks";

		/// <summary>
		/// Name of the icon's notification badge child (hidden on the clone).
		/// </summary>
		private const string NotificationsChildName = "Notifications";

		/// <summary>
		/// Path of the icon's image child (sprite target).
		/// </summary>
		private const string IconImagePath = "Mask/Image";

		/// <summary>
		/// Name of the icon's label child.
		/// </summary>
		private const string LabelChildName = "Label";

		/// <summary>
		/// Logical name of the embedded icon resource file (matched by suffix).
		/// </summary>
		private const string EmbeddedIconFileName = "appicon.png";

		/// <summary>
		/// Maximum wall-clock time (unscaled seconds) to wait for the phone UI before giving up.
		/// </summary>
		private const float InjectionTimeoutSeconds = 60f;

		/// <summary>
		/// The active app instance for this session; null when not injected.
		/// </summary>
		private static StackConfigApp? _app;

		/// <summary>
		/// Cached embedded icon sprite (session lifetime).
		/// </summary>
		private static Sprite? _iconSprite;

		/// <summary>
		/// Backing texture of <see cref="_iconSprite"/>; kept alive so the sprite stays valid.
		/// </summary>
		private static Texture2D? _iconTexture;

		/// <summary>
		/// Incremented whenever "Main" unloads; polling routines abort when their captured
		/// generation goes stale.
		/// </summary>
		private static int _injectionGeneration;

#if IL2CPP
		// IL2CPP: the generated UnityEngine.Events.UnityAction is a sealed class that accepts a
		// managed System.Action via an Il2CppInterop implicit conversion; method groups and lambdas
		// cannot convert to it directly, so the managed delegate is cached in a field.
		private static System.Action? _iconClickHandler;
#else
		// MONO: UnityEngine.Events.UnityAction is a real delegate.
		private static UnityEngine.Events.UnityAction? _iconClickHandler;
#endif

		/// <summary>
		/// Starts the bounded polling routine that injects the Stacks app icon once the phone UI
		/// exists. Safe to call repeatedly; injection happens at most once per "Main" scene load.
		/// </summary>
		public static void BeginInjection()
		{
			try
			{
				if (_app != null)
				{
					MelonLogger.Msg("S1StackCustomization: Stacks phone app already injected this session; skipping.");
					return;
				}

				MelonLogger.Msg("S1StackCustomization: waiting for the phone UI to inject the Stacks app icon...");
				MelonCoroutines.Start(InjectionRoutine());
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: failed to start phone app injection: {ex}");
			}
		}

		/// <summary>
		/// Resets all static injection state after the "Main" scene unloads so re-entering "Main"
		/// injects exactly once and never leaves duplicate icons.
		/// </summary>
		public static void ResetForSceneUnload()
		{
			try
			{
				_injectionGeneration++;

				if (_app != null)
				{
					_app.Detach();
					_app = null;
				}

				_iconClickHandler = null;
				MelonLogger.Msg("S1StackCustomization: phone app state reset after Main scene unload.");
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error resetting phone app state: {ex}");
			}
		}

		/// <summary>
		/// Polls (bounded, main thread) until the phone UI singletons and a real app-icon container
		/// with at least one Button child exist, then performs the injection.
		/// </summary>
		private static IEnumerator InjectionRoutine()
		{
			int generation = _injectionGeneration;
			float deadline = Time.unscaledTime + InjectionTimeoutSeconds;

			while (Time.unscaledTime < deadline)
			{
				if (generation != _injectionGeneration)
				{
					// "Main" was unloaded while waiting; a newer routine owns injection now.
					yield break;
				}

				try
				{
					if (TryFindInjectionTarget(out Transform? container, out GameObject? sourceIcon)
						&& container != null && sourceIcon != null)
					{
						Inject(container, sourceIcon);
						yield break;
					}
				}
				catch (Exception ex)
				{
					MelonLogger.Error($"S1StackCustomization: phone app injection failed: {ex}");
					yield break;
				}

				yield return null;
			}

			if (generation == _injectionGeneration)
			{
				MelonLogger.Error(
					"S1StackCustomization: timed out waiting for the phone UI (Phone/HomeScreen/AppsCanvas "
					+ "or the AppIcons container); the Stacks app icon was not injected.");
			}
		}

		/// <summary>
		/// Locates the real "AppIcons" container under the phone HomeScreen. When other mods reparent
		/// or stub the container (for example a scroll patch that leaves a hidden "AppIcons" stub as a
		/// direct child), the active container that actually holds Button children wins.
		/// </summary>
		/// <param name="container">The chosen icon container, or null when none is usable yet.</param>
		/// <param name="sourceIcon">The first icon child with a Button component, or null.</param>
		/// <returns>True when a container and a source icon were found.</returns>
		private static bool TryFindInjectionTarget(out Transform? container, out GameObject? sourceIcon)
		{
			container = null;
			sourceIcon = null;

			if (!PlayerSingleton<S1Phone>.InstanceExists
				|| !PlayerSingleton<HomeScreen>.InstanceExists
				|| !PlayerSingleton<AppsCanvas>.InstanceExists)
			{
				return false;
			}

			Transform? homeRoot = PlayerSingleton<HomeScreen>.Instance.transform;
			if (homeRoot == null)
			{
				return false;
			}

			Transform? best = null;
			Transform? fallback = null;
			CollectAppIconsCandidates(homeRoot, ref best, ref fallback);

			Transform? chosen = best ?? fallback;
			if (chosen == null)
			{
				return false;
			}

			GameObject? icon = FindFirstButtonChild(chosen);
			if (icon == null)
			{
				// Container exists but its icons have not spawned yet; keep polling.
				return false;
			}

			container = chosen;
			sourceIcon = icon;
			return true;
		}

		/// <summary>
		/// Depth-first search for descendants named "AppIcons"; prefers an active container that holds
		/// Button children, otherwise remembers the first match as a fallback.
		/// </summary>
		/// <param name="root">Transform to search under.</param>
		/// <param name="best">Receives the best active container candidate.</param>
		/// <param name="fallback">Receives the first fallback candidate.</param>
		private static void CollectAppIconsCandidates(Transform root, ref Transform? best, ref Transform? fallback)
		{
			if (root == null)
			{
				return;
			}

			if (string.Equals(root.name, ContainerName, StringComparison.Ordinal))
			{
				if (root.gameObject.activeInHierarchy && HasButtonChild(root))
				{
					if (best == null)
					{
						best = root;
					}
				}
				else if (fallback == null)
				{
					fallback = root;
				}
			}

			for (int i = 0; i < root.childCount; i++)
			{
				CollectAppIconsCandidates(root.GetChild(i), ref best, ref fallback);
			}
		}

		/// <summary>
		/// Returns true when the container has at least one child with a Button component.
		/// </summary>
		/// <param name="container">Candidate icon container.</param>
		private static bool HasButtonChild(Transform container)
		{
			for (int i = 0; i < container.childCount; i++)
			{
				if (container.GetChild(i).GetComponent<Button>() != null)
				{
					return true;
				}
			}

			return false;
		}

		/// <summary>
		/// Returns the first child of the container that has a Button component (a game app icon).
		/// </summary>
		/// <param name="container">Icon container.</param>
		private static GameObject? FindFirstButtonChild(Transform container)
		{
			for (int i = 0; i < container.childCount; i++)
			{
				Transform child = container.GetChild(i);
				if (child.GetComponent<Button>() != null)
				{
					return child.gameObject;
				}
			}

			return null;
		}

		/// <summary>
		/// Clones (or reuses) the Stacks app icon, re-wires it, and attaches the app instance.
		/// </summary>
		/// <param name="container">The icon container to inject into.</param>
		/// <param name="sourceIcon">An existing game icon used as the clone source.</param>
		private static void Inject(Transform container, GameObject sourceIcon)
		{
			GameObject? icon = null;
			try
			{
				if (_app != null)
				{
					return;
				}

				icon = GetOrCreateIcon(container, sourceIcon);
				IconLabelInfo labelInfo = WireIcon(icon);

				UISelectable? selectable = icon.GetComponent<UISelectable>();
				RegisterSelectableForGamepad(selectable);

				var app = new StackConfigApp();
				app.Attach(selectable, labelInfo.Kind, labelInfo.LegacyFont, labelInfo.TmpFont);
				_app = app;

				MelonLogger.Msg("S1StackCustomization: Stacks phone app injected; open it from the phone home screen.");
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: failed to inject the Stacks phone app: {ex}");
				if (icon != null)
				{
					Object.Destroy(icon);
				}
			}
		}

		/// <summary>
		/// Returns a deterministically named clone of the source icon, or reuses an existing clone to
		/// guarantee that re-entry can never produce duplicate icons.
		/// </summary>
		/// <param name="container">The icon container.</param>
		/// <param name="sourceIcon">An existing game icon used as the clone source.</param>
		private static GameObject GetOrCreateIcon(Transform container, GameObject sourceIcon)
		{
			Transform? existing = container.Find(IconObjectName);
			if (existing != null)
			{
				MelonLogger.Warning(
					$"S1StackCustomization: found an existing '{IconObjectName}' in the icon container; "
					+ "reusing it instead of cloning a duplicate.");
				return existing.gameObject;
			}

			GameObject icon = Object.Instantiate(sourceIcon, container);
			icon.name = IconObjectName;
			return icon;
		}

		/// <summary>
		/// Renames, hides the notification badge, relabels, reskins, and rewires the cloned icon.
		/// </summary>
		/// <param name="icon">The cloned icon GameObject.</param>
		/// <returns>The label text component detection (kind and font) used to configure the app panel.</returns>
		private static IconLabelInfo WireIcon(GameObject icon)
		{
			Transform? notifications = icon.transform.Find(NotificationsChildName);
			if (notifications != null)
			{
				notifications.gameObject.SetActive(false);
			}
			else
			{
				MelonLogger.Warning("S1StackCustomization: cloned icon has no 'Notifications' child; nothing to hide.");
			}

			IconLabelInfo labelInfo = ResolveIconLabel(icon);

			EnsureEmbeddedSprite();
			Image? iconImage = icon.transform.Find(IconImagePath)?.GetComponent<Image>();
			if (iconImage != null)
			{
				if (_iconSprite != null)
				{
					iconImage.sprite = _iconSprite;
				}
				else
				{
					MelonLogger.Warning(
						"S1StackCustomization: embedded icon resource is missing; keeping the cloned icon's original sprite.");
				}
			}
			else
			{
				MelonLogger.Warning("S1StackCustomization: cloned icon has no 'Mask/Image' Image component; sprite left unchanged.");
			}

			Button? button = icon.GetComponent<Button>();
			if (button == null)
			{
				throw new InvalidOperationException("The cloned phone icon has no Button component.");
			}

			button.onClick.RemoveAllListeners();
			_iconClickHandler = HandleIconClick;
			button.onClick.AddListener(_iconClickHandler);
			return labelInfo;
		}

		/// <summary>
		/// Makes the cloned icon reachable by gamepad navigation. The game's UISelectable may already
		/// auto-register into the phone panel on Awake (serialized prefab flag); manual registration is
		/// only performed when it did not, and UIPanel.AddSelectable itself ignores duplicates.
		/// </summary>
		/// <param name="selectable">The cloned icon's UISelectable component, if any.</param>
		private static void RegisterSelectableForGamepad(UISelectable? selectable)
		{
			if (selectable == null)
			{
				MelonLogger.Warning(
					"S1StackCustomization: cloned icon has no UISelectable; gamepad navigation will not reach it.");
				return;
			}

			if (selectable.ParentPanel != null)
			{
				MelonLogger.Msg(
					"S1StackCustomization: cloned icon UISelectable auto-registered with the phone panel (gamepad navigation ready).");
				return;
			}

			UIPanel? parentPanel = selectable.GetComponentInParent<UIPanel>();
			if (parentPanel != null)
			{
				parentPanel.AddSelectable(selectable);
				MelonLogger.Msg(
					"S1StackCustomization: registered cloned icon UISelectable with the phone panel (gamepad navigation ready).");
			}
			else
			{
				MelonLogger.Warning(
					"S1StackCustomization: cloned icon has no parent UIPanel; gamepad navigation may not reach it.");
			}
		}

		/// <summary>
		/// Loads the embedded app icon PNG (if present) into a sprite, once per session.
		/// </summary>
		private static void EnsureEmbeddedSprite()
		{
			if (_iconSprite != null)
			{
				return;
			}

			_iconSprite = LoadEmbeddedSprite();
			if (_iconSprite == null)
			{
				MelonLogger.Warning(
					$"S1StackCustomization: embedded icon resource '{EmbeddedIconFileName}' is missing; "
					+ "the cloned game icon sprite is kept as-is.");
			}
		}

		/// <summary>
		/// Loads the embedded "appicon.png" resource (matched by suffix, so the resource name is not
		/// hardcoded) into a Sprite. Returns null when the resource is absent or unreadable.
		/// </summary>
		private static Sprite? LoadEmbeddedSprite()
		{
			try
			{
				System.Reflection.Assembly assembly = System.Reflection.Assembly.GetExecutingAssembly();
				string? resourceName = null;
				foreach (string name in assembly.GetManifestResourceNames())
				{
					if (name.EndsWith(EmbeddedIconFileName, StringComparison.OrdinalIgnoreCase))
					{
						resourceName = name;
						break;
					}
				}

				if (resourceName == null)
				{
					return null;
				}

				using (System.IO.Stream? stream = assembly.GetManifestResourceStream(resourceName))
				{
					if (stream == null)
					{
						return null;
					}

					byte[] data = new byte[stream.Length];
					int totalRead = 0;
					while (totalRead < data.Length)
					{
						int read = stream.Read(data, totalRead, data.Length - totalRead);
						if (read <= 0)
						{
							break;
						}

						totalRead += read;
					}

					Texture2D texture = new Texture2D(2, 2);
					if (!ImageConversion.LoadImage(texture, data))
					{
						Object.Destroy(texture);
						return null;
					}

					Sprite? sprite = Sprite.Create(
						texture,
						new Rect(0, 0, texture.width, texture.height),
						new Vector2(0.5f, 0.5f));
					if (sprite == null)
					{
						Object.Destroy(texture);
						return null;
					}

					_iconTexture = texture;
					MelonLogger.Msg($"S1StackCustomization: embedded app icon loaded from resource '{resourceName}'.");
					return sprite;
				}
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: failed to load the embedded app icon: {ex}");
				return null;
			}
		}

		/// <summary>
		/// Resolves the label text component of the cloned icon with a degradation chain: legacy
		/// UnityEngine.UI.Text on the "Label" child, TextMeshPro text on the "Label" child, legacy Text
		/// anywhere under the icon root, then TextMeshPro anywhere under the icon root. The shipped icon
		/// prefab's label may expose either component type, so both are searched on both runtimes. Sets
		/// the label text on the first component found and reports the detected kind and font for the app.
		/// </summary>
		/// <param name="icon">The cloned icon GameObject.</param>
		/// <returns>
		/// The detected label component kind and font; legacy kind with null fonts when no text component
		/// was found anywhere (the app then degrades exactly as before, with its "no font" warning).
		/// </returns>
		private static IconLabelInfo ResolveIconLabel(GameObject icon)
		{
			Transform? labelChild = icon.transform.Find(LabelChildName);

			Text? legacyText = labelChild?.GetComponent<Text>();
			if (legacyText != null)
			{
				legacyText.text = IconLabel;
				return new IconLabelInfo(PhoneLabelTextKind.Legacy, legacyText.font, null);
			}

			S1TmpTextComponent? tmpText = labelChild?.GetComponent<S1TmpTextComponent>();
			if (tmpText != null)
			{
				tmpText.text = IconLabel;
				return new IconLabelInfo(PhoneLabelTextKind.TextMeshPro, null, tmpText.font);
			}

			legacyText = icon.GetComponentInChildren<Text>();
			if (legacyText != null)
			{
				legacyText.text = IconLabel;
				return new IconLabelInfo(PhoneLabelTextKind.Legacy, legacyText.font, null);
			}

			tmpText = icon.GetComponentInChildren<S1TmpTextComponent>();
			if (tmpText != null)
			{
				tmpText.text = IconLabel;
				return new IconLabelInfo(PhoneLabelTextKind.TextMeshPro, null, tmpText.font);
			}

			MelonLogger.Warning(
				"S1StackCustomization: cloned icon has no label text component (searched legacy Text and TMP text on the "
				+ $"'{LabelChildName}' child and under the icon root); label left unchanged.");
			return new IconLabelInfo(PhoneLabelTextKind.Legacy, null, null);
		}

		/// <summary>
		/// Handles clicks on the Stacks app icon (toggles the app, mirroring the native
		/// App&lt;T&gt;.ShortcutClicked behaviour).
		/// </summary>
		private static void HandleIconClick()
		{
			try
			{
				if (_app == null)
				{
					MelonLogger.Warning("S1StackCustomization: Stacks icon clicked but no app instance is active.");
					return;
				}

				_app.ToggleOpen();
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error handling Stacks app icon click: {ex}");
			}
		}

		/// <summary>
		/// The label text component detected on the cloned phone app icon: which component kind the
		/// game's phone UI uses for icon labels, plus the font that component uses (null when the
		/// component exists but carries no font, or when no text component was found).
		/// </summary>
		private readonly struct IconLabelInfo
		{
			/// <summary>
			/// Initializes the detection result.
			/// </summary>
			/// <param name="kind">The detected text component kind.</param>
			/// <param name="legacyFont">The legacy UnityEngine.Font of a legacy Text label; null for TMP or when not found.</param>
			/// <param name="tmpFont">The TMP font asset of a TMP label; null for legacy or when not found.</param>
			public IconLabelInfo(PhoneLabelTextKind kind, Font? legacyFont, S1TmpFontAsset? tmpFont)
			{
				Kind = kind;
				LegacyFont = legacyFont;
				TmpFont = tmpFont;
			}

			/// <summary>
			/// The detected text component kind.
			/// </summary>
			public readonly PhoneLabelTextKind Kind;

			/// <summary>
			/// The legacy UnityEngine.Font used by the label, or null.
			/// </summary>
			public readonly Font? LegacyFont;

			/// <summary>
			/// The TMP font asset used by the label, or null.
			/// </summary>
			public readonly S1TmpFontAsset? TmpFont;
		}
	}
}