// File: src/Phone/StackConfigApp.cs
// Purpose: Lifecycle and open/close coordination for the injected Stacks phone app
// Author: GTx

#nullable enable

using System;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
#if IL2CPP
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Phone;
using S1Phone = Il2CppScheduleOne.UI.Phone.Phone;
using S1TmpFontAsset = Il2CppTMPro.TMP_FontAsset;
using S1TmpTextComponent = Il2CppTMPro.TextMeshProUGUI;
using S1TmpTextAlignment = Il2CppTMPro.TextAlignmentOptions;
#elif MONO
using ScheduleOne;
using ScheduleOne.DevUtilities;
using ScheduleOne.PlayerScripts;
using ScheduleOne.UI.Phone;
using S1Phone = ScheduleOne.UI.Phone.Phone;
using S1TmpFontAsset = TMPro.TMP_FontAsset;
using S1TmpTextComponent = TMPro.TextMeshProUGUI;
using S1TmpTextAlignment = TMPro.TextAlignmentOptions;
#endif

namespace S1StackCustomization.Phone
{
	/// <summary>
	/// The kind of text component the game's phone UI uses for app icon labels. The Stacks app panel
	/// builds its content text components to match the kind detected on the cloned icon's label, so
	/// panel text renders with the same component type (and font) the game itself uses.
	/// </summary>
	public enum PhoneLabelTextKind
	{
		/// <summary>Legacy UnityEngine.UI.Text components; the font is a UnityEngine.Font.</summary>
		Legacy,

		/// <summary>TextMeshPro components; the font is a TMP font asset.</summary>
		TextMeshPro,
	}

	/// <summary>
	/// The Stacks phone app: builds the content panel under the game's AppsCanvas (top-anchored
	/// chrome plus the scrollable per-item stack editor) and coordinates opening/closing using
	/// only public game APIs. The open/close sequence mirrors the native <c>App&lt;T&gt;.SetOpen</c>
	/// pattern (AppsCanvas/HomeScreen visibility, phone orientation, look offset, <c>S1Phone.ActiveApp</c>
	/// bookkeeping, and the UIScreenManager screen stack).
	/// </summary>
	/// <remarks>
	/// All Unity work happens on the main thread (driven by the injector's MelonCoroutines routine and
	/// game event callbacks). Delegate subscriptions are cached in fields and removed in <see cref="Detach"/>.
	/// </remarks>
	public sealed class StackConfigApp
	{
		/// <summary>
		/// Name of the app panel GameObject (child of the game AppsCanvas).
		/// </summary>
		private const string PanelObjectName = "S1Stacks_AppPanel";

		/// <summary>
		/// Name of the content root GameObject inside the app panel.
		/// </summary>
		private const string ContentObjectName = "S1Stacks_AppContent";

		/// <summary>
		/// Name of the solid backdrop GameObject covering the app content area.
		/// </summary>
		private const string BackdropObjectName = "S1Stacks_Background";

		/// <summary>
		/// Phone look-offset multiplier while a horizontal app is open (native apps use 0.6).
		/// </summary>
		private const float HorizontalLookOffsetMultiplier = 0.6f;

		/// <summary>
		/// Phone look-offset multiplier when no app is open (native apps use 1).
		/// </summary>
		private const float NeutralLookOffsetMultiplier = 1f;

		/// <summary>
		/// Tracks whether this app is currently open.
		/// </summary>
		private bool _isOpen;

		/// <summary>
		/// The app panel GameObject (child of the AppsCanvas transform).
		/// </summary>
		private GameObject? _panel;

		/// <summary>
		/// The content root inside the panel; toggled with the open state.
		/// </summary>
		private GameObject? _content;

		/// <summary>
		/// The game screen component registered with the UIScreenManager while open.
		/// </summary>
		private UIScreen? _screen;

		/// <summary>
		/// The cloned home-screen icon's selectable, used to restore gamepad focus.
		/// </summary>
		private UISelectable? _iconSelectable;

		/// <summary>
		/// The text component kind detected on the cloned icon's label; drives the component type built
		/// for the panel text.
		/// </summary>
		private PhoneLabelTextKind _labelKind;

		/// <summary>
		/// Legacy font reused from the cloned icon's label, when the label uses legacy Text.
		/// </summary>
		private Font? _font;

		/// <summary>
		/// TMP font asset reused from the cloned icon's label, when the label uses TextMeshPro.
		/// </summary>
		private S1TmpFontAsset? _tmpFont;

		/// <summary>
		/// The discovered-item count label (legacy Text) refreshed on every open; null when the label uses TMP.
		/// </summary>
		private Text? _countLegacyText;

		/// <summary>
		/// The discovered-item count label (TMP) refreshed on every open; null when the label uses legacy Text.
		/// </summary>
		private S1TmpTextComponent? _countTmpText;

		/// <summary>
		/// Cached delegate for <c>Phone.closeApps</c> (kept to allow unsubscription).
		/// </summary>
		private System.Action? _closeAppsAction;

		/// <summary>
		/// Cached delegate for <c>Phone.onPhoneClosed</c> (kept to allow unsubscription).
		/// </summary>
		private System.Action? _phoneClosedAction;

		/// <summary>
		/// Cached exit-listener delegate (kept to allow deregistration).
		/// </summary>
		private GameInput.ExitDelegate? _exitDelegate;

		/// <summary>
		/// The per-item stack editor hosted inside the app content; rebuilt with every injection.
		/// </summary>
		private StackEditorUi? _editor;

		/// <summary>
		/// Horizontal width of the top-anchored chrome labels.
		/// </summary>
		private const float ChromeWidth = 600f;

		/// <summary>
		/// Top offset of the title label from the content root's top edge.
		/// </summary>
		private const float TitleTopOffset = -6f;

		/// <summary>
		/// Height of the title label.
		/// </summary>
		private const float TitleHeight = 52f;

		/// <summary>
		/// Top offset of the discovered-item count label from the content root's top edge.
		/// </summary>
		private const float CountTopOffset = -64f;

		/// <summary>
		/// Height of the count label.
		/// </summary>
		private const float CountHeight = 30f;

		/// <summary>
		/// Top offset of the hint label from the content root's top edge.
		/// </summary>
		private const float HintTopOffset = -100f;

		/// <summary>
		/// Height of the hint label.
		/// </summary>
		private const float HintHeight = 24f;

		/// <summary>
		/// Pixels the editor scroll region is inset from the content root's top edge (clears the chrome).
		/// </summary>
		private const float EditorTopInset = 136f;

		/// <summary>
		/// Solid (alpha 1) background color of the app content area; hides the game world while the app is open.
		/// </summary>
		private static readonly Color AppBackgroundColor = new Color(0.08f, 0.08f, 0.10f, 1f);

		/// <summary>
		/// Builds the panel, subscribes to phone events, and registers the exit listener.
		/// </summary>
		/// <param name="iconSelectable">The cloned icon's UISelectable, if any (used to restore gamepad focus).</param>
		/// <param name="labelKind">The text component kind detected on the cloned icon's label; panel text is built to match.</param>
		/// <param name="legacyFont">Legacy UnityEngine.Font reused from the cloned icon's label when <paramref name="labelKind"/> is Legacy; may be null.</param>
		/// <param name="tmpFont">TMP font asset reused from the cloned icon's label when <paramref name="labelKind"/> is TextMeshPro; may be null.</param>
		public void Attach(UISelectable? iconSelectable, PhoneLabelTextKind labelKind, Font? legacyFont, S1TmpFontAsset? tmpFont)
		{
			_iconSelectable = iconSelectable;
			_labelKind = labelKind;
			_font = legacyFont;
			_tmpFont = tmpFont;

			bool hasPanelFont = _labelKind == PhoneLabelTextKind.TextMeshPro ? _tmpFont != null : _font != null;
			if (!hasPanelFont)
			{
				MelonLogger.Warning(
					"S1StackCustomization: no font available for the Stacks app panel; text may be invisible.");
			}

			BuildPanel();
			SubscribeToPhoneEvents();
		}

		/// <summary>
		/// Toggles the app open/closed state (mirrors the native icon shortcut behaviour).
		/// </summary>
		public void ToggleOpen()
		{
			SetOpen(!_isOpen);
		}

		/// <summary>
		/// Opens or closes the app, mirroring the native <c>App&lt;T&gt;.SetOpen</c> coordination:
		/// AppsCanvas/HomeScreen visibility, phone orientation and look offset, <c>S1Phone.ActiveApp</c>
		/// bookkeeping, and the UIScreenManager screen stack.
		/// </summary>
		/// <param name="open">True to open the app, false to close it.</param>
		public void SetOpen(bool open)
		{
			try
			{
				if (open && _panel == null)
				{
					MelonLogger.Error("S1StackCustomization: cannot open the Stacks app; the app panel is missing.");
					return;
				}

				if (open && PlayerSingleton<S1Phone>.InstanceExists)
				{
					// Mirror the native App<T>.SetOpen warning when another app is already active.
					GameObject? activeApp = S1Phone.ActiveApp;
					if (activeApp != null && _panel != null && activeApp != _panel)
					{
						MelonLogger.Warning(
							$"S1StackCustomization: phone app '{activeApp.name}' is already open; opening Stacks on top of it.");
					}
				}

				_isOpen = open;
				if (open)
				{
					RefreshCountLabel();
				}

				// Native App<T>.SetOpen coordination through public APIs only.
				if (PlayerSingleton<AppsCanvas>.InstanceExists)
				{
					PlayerSingleton<AppsCanvas>.Instance.SetIsOpen(open);
				}

				if (PlayerSingleton<HomeScreen>.InstanceExists)
				{
					PlayerSingleton<HomeScreen>.Instance.SetIsOpen(!open);
				}

				if (open)
				{
					if (PlayerSingleton<S1Phone>.InstanceExists)
					{
						S1Phone.Instance.SetIsHorizontal(true);
						S1Phone.Instance.SetLookOffsetMultiplier(HorizontalLookOffsetMultiplier);
					}

					if (_panel != null)
					{
						S1Phone.ActiveApp = _panel;
					}

					if (_iconSelectable != null && PlayerSingleton<HomeScreen>.InstanceExists)
					{
						PlayerSingleton<HomeScreen>.Instance.LastSelectedSelectable = _iconSelectable;
					}

					if (_screen != null && Singleton<UIScreenManager>.InstanceExists)
					{
						Singleton<UIScreenManager>.Instance.AddScreen(_screen);
					}

					if (_content != null)
					{
						_content.SetActive(true);
					}

					// Enable gamepad navigation and axis scrolling for the editor rows now that
					// they are active (AddScreen above ran while the content was still hidden).
					if (_editor != null)
					{
						_editor.AttachToScreen(_screen);
					}
				}
				else
				{
					if (_panel != null && S1Phone.ActiveApp == _panel)
					{
						S1Phone.ActiveApp = null;
					}

					if (_screen != null && Singleton<UIScreenManager>.InstanceExists)
					{
						Singleton<UIScreenManager>.Instance.RemoveScreen(_screen);
					}

					if (PlayerSingleton<S1Phone>.InstanceExists)
					{
						S1Phone.Instance.SetIsHorizontal(false);
						S1Phone.Instance.SetLookOffsetMultiplier(NeutralLookOffsetMultiplier);
					}

					if (Singleton<CursorManager>.InstanceExists)
					{
						Singleton<CursorManager>.Instance.SetCursorAppearance(CursorManager.ECursorType.Default);
					}

					if (_content != null)
					{
						_content.SetActive(false);
					}
				}
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error {(open ? "opening" : "closing")} the Stacks app: {ex}");
			}
		}

		/// <summary>
		/// Unsubscribes all game events, deregisters the exit listener, destroys the panel, and resets
		/// the app state. Safe to call more than once.
		/// </summary>
		public void Detach()
		{
			try
			{
				if (_exitDelegate != null)
				{
					GameInput.DeregisterExitListener(_exitDelegate);
					_exitDelegate = null;
				}

				if (PlayerSingleton<S1Phone>.InstanceExists)
				{
					S1Phone phone = PlayerSingleton<S1Phone>.Instance;
					if (_closeAppsAction != null)
					{
						phone.closeApps -= _closeAppsAction;
						_closeAppsAction = null;
					}

					if (_phoneClosedAction != null)
					{
						phone.onPhoneClosed -= _phoneClosedAction;
						_phoneClosedAction = null;
					}

					if (_panel != null && S1Phone.ActiveApp == _panel)
					{
						S1Phone.ActiveApp = null;
					}
				}

				if (_panel != null)
				{
					Object.Destroy(_panel);
					_panel = null;
				}

				_content = null;
				_screen = null;
				_editor = null;
				_countLegacyText = null;
				_countTmpText = null;
				_iconSelectable = null;
				_labelKind = PhoneLabelTextKind.Legacy;
				_font = null;
				_tmpFont = null;
				_isOpen = false;
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error detaching the Stacks app: {ex}");
			}
		}

		/// <summary>
		/// Subscribes to the phone close events and registers the exit-key listener, mirroring the
		/// native App&lt;T&gt;.Start wiring.
		/// </summary>
		private void SubscribeToPhoneEvents()
		{
			try
			{
				if (!PlayerSingleton<S1Phone>.InstanceExists)
				{
					MelonLogger.Error("S1StackCustomization: Phone instance missing; cannot subscribe to phone events.");
					return;
				}

				S1Phone phone = PlayerSingleton<S1Phone>.Instance;

				_closeAppsAction = HandleCloseApps;
				phone.closeApps += _closeAppsAction;

				_phoneClosedAction = HandlePhoneClosed;
				phone.onPhoneClosed += _phoneClosedAction;

				CreateExitDelegate();
				GameInput.RegisterExitListener(_exitDelegate, 1);
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error subscribing to phone events: {ex}");
			}
		}

		/// <summary>
		/// Creates the IL2CPP-safe / Mono-native exit delegate instance.
		/// </summary>
		private void CreateExitDelegate()
		{
#if IL2CPP
			// IL2CPP: convert the managed handler to the generated game delegate type.
			_exitDelegate = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GameInput.ExitDelegate>(
				new System.Action<ExitAction>(HandleExit));
#else
			_exitDelegate = new GameInput.ExitDelegate(HandleExit);
#endif
		}

		/// <summary>
		/// Closes the app when the exit key is pressed while it is open (mirrors App&lt;T&gt;.Exit).
		/// </summary>
		/// <param name="exit">The game's exit action.</param>
		private void HandleExit(ExitAction exit)
		{
			try
			{
				if (exit.Used || !_isOpen)
				{
					return;
				}

				if (!PlayerSingleton<S1Phone>.InstanceExists)
				{
					return;
				}

				S1Phone phone = PlayerSingleton<S1Phone>.Instance;
				if (!phone.IsOpen || !phone.State.IsAcceptingInput)
				{
					return;
				}

				exit.Used = true;
				SetOpen(false);
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error in exit-key handler: {ex}");
			}
		}

		/// <summary>
		/// Closes the app when the game requests all phone apps to close.
		/// </summary>
		private void HandleCloseApps()
		{
			try
			{
				if (_isOpen)
				{
					SetOpen(false);
				}
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error in phone closeApps handler: {ex}");
			}
		}

		/// <summary>
		/// Closes the app when the phone itself is closed, so no stale open state survives.
		/// </summary>
		private void HandlePhoneClosed()
		{
			try
			{
				if (_isOpen)
				{
					SetOpen(false);
				}
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error in phone-closed handler: {ex}");
			}
		}

		/// <summary>
		/// Builds the app panel under the AppsCanvas transform and its minimal content root.
		/// </summary>
		private void BuildPanel()
		{
			if (!PlayerSingleton<AppsCanvas>.InstanceExists)
			{
				MelonLogger.Error("S1StackCustomization: AppsCanvas instance missing; cannot build the Stacks app panel.");
				return;
			}

			Transform canvasTransform = PlayerSingleton<AppsCanvas>.Instance.transform;

			GameObject panel = new GameObject(PanelObjectName);
			RectTransform panelRect = panel.AddComponent<RectTransform>();
			panelRect.SetParent(canvasTransform, false);
			ConfigureFullStretch(panelRect);
			panel.layer = canvasTransform.gameObject.layer;
			_panel = panel;
			_screen = panel.AddComponent<UIScreen>();

			GameObject content = new GameObject(ContentObjectName);
			RectTransform contentRect = content.AddComponent<RectTransform>();
			contentRect.SetParent(panel.transform, false);
			ConfigureFullStretch(contentRect);
			_content = content;

			// Solid, non-interactive backdrop so the game world never shows through the app while
			// it is open; first child of the content root, so it renders behind chrome and editor.
			GameObject backdrop = new GameObject(BackdropObjectName);
			RectTransform backdropRect = backdrop.AddComponent<RectTransform>();
			backdropRect.SetParent(contentRect, false);
			ConfigureFullStretch(backdropRect);
			backdrop.layer = content.layer;
			Image backdropImage = backdrop.AddComponent<Image>();
			backdropImage.color = AppBackgroundColor;
			backdropImage.raycastTarget = false;

			BuildContent(contentRect);

			// Hidden until the app is first opened.
			content.SetActive(false);
		}

		/// <summary>
		/// Builds the app content: top-anchored chrome (title, discovered-item count, hint line)
		/// and the scrollable per-item stack editor. The text component type of each chrome label
		/// matches the kind detected on the cloned icon's label.
		/// </summary>
		/// <param name="parent">Content root RectTransform.</param>
		private void BuildContent(RectTransform parent)
		{
			Component countComponent = CreateTopAnchoredText(parent, "S1Stacks_TitleLabel", "Stacks", 40, TitleTopOffset, TitleHeight);
			Component countLabel = CreateTopAnchoredText(parent, "S1Stacks_CountLabel", string.Empty, 20, CountTopOffset, CountHeight);
			CreateTopAnchoredText(parent, "S1Stacks_HintLabel", "Changes save immediately.", 16, HintTopOffset, HintHeight);

			if (countComponent is Text legacyCount)
			{
				_countLegacyText = legacyCount;
			}
			else if (countComponent is S1TmpTextComponent tmpCount)
			{
				_countTmpText = tmpCount;
			}

			_editor = new StackEditorUi(_labelKind, _font, _tmpFont);
			_editor.Build(parent, EditorTopInset);
		}

		/// <summary>
		/// Creates a top-anchored, horizontally centered text element inside the content root, using
		/// the text component kind detected on the cloned icon's label (legacy UnityEngine.UI.Text or
		/// TextMeshProUGUI).
		/// </summary>
		/// <param name="parent">Content root RectTransform.</param>
		/// <param name="objectName">GameObject name.</param>
		/// <param name="text">Initial text.</param>
		/// <param name="fontSize">Font size.</param>
		/// <param name="topOffset">Offset of the element's top edge from the content root's top edge (negative).</param>
		/// <param name="height">Element height.</param>
		/// <returns>The created text component: legacy Text or TMP TextMeshProUGUI, per the detected kind.</returns>
		private Component CreateTopAnchoredText(RectTransform parent, string objectName, string text, int fontSize, float topOffset, float height)
		{
			GameObject labelObject = new GameObject(objectName);
			RectTransform rect = labelObject.AddComponent<RectTransform>();
			rect.SetParent(parent, false);
			rect.anchorMin = new Vector2(0.5f, 1f);
			rect.anchorMax = new Vector2(0.5f, 1f);
			rect.pivot = new Vector2(0.5f, 1f);
			rect.sizeDelta = new Vector2(ChromeWidth, height);
			rect.anchoredPosition = new Vector2(0f, topOffset);
			rect.localRotation = Quaternion.identity;
			rect.localScale = Vector3.one;
			labelObject.layer = parent.gameObject.layer;

			if (_labelKind == PhoneLabelTextKind.TextMeshPro)
			{
				S1TmpTextComponent tmpLabel = labelObject.AddComponent<S1TmpTextComponent>();
				tmpLabel.text = text;
				tmpLabel.fontSize = fontSize;
				tmpLabel.alignment = S1TmpTextAlignment.Center;
				tmpLabel.color = Color.white;
				if (_tmpFont != null)
				{
					tmpLabel.font = _tmpFont;
				}

				return tmpLabel;
			}

			Text legacyLabel = labelObject.AddComponent<Text>();
			legacyLabel.text = text;
			legacyLabel.fontSize = fontSize;
			legacyLabel.alignment = TextAnchor.MiddleCenter;
			legacyLabel.color = Color.white;
			if (_font != null)
			{
				legacyLabel.font = _font;
			}

			return legacyLabel;
		}

		/// <summary>
		/// Refreshes the discovered-item count label from the session catalog (no registry re-scan).
		/// </summary>
		private void RefreshCountLabel()
		{
			Text? legacyCount = _countLegacyText;
			S1TmpTextComponent? tmpCount = _countTmpText;
			if (legacyCount == null && tmpCount == null)
			{
				return;
			}

			try
			{
				int count = Config.StackConfigManager.CatalogCount;
				string value = $"Discovered storable items: {count}";
				if (legacyCount != null)
				{
					legacyCount.text = value;
				}

				if (tmpCount != null)
				{
					tmpCount.text = value;
				}
			}
			catch (Exception ex)
			{
				if (legacyCount != null)
				{
					legacyCount.text = "Discovered storable items: unavailable";
				}

				if (tmpCount != null)
				{
					tmpCount.text = "Discovered storable items: unavailable";
				}

				MelonLogger.Error($"S1StackCustomization: error refreshing the discovered-item count: {ex}");
			}
		}

		/// <summary>
		/// Stretches a RectTransform to fully cover its parent.
		/// </summary>
		/// <param name="rect">The RectTransform to configure.</param>
		private static void ConfigureFullStretch(RectTransform rect)
		{
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;
			rect.localRotation = Quaternion.identity;
			rect.localScale = Vector3.one;
		}
	}
}