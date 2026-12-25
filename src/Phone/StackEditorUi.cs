// File: src/Phone/StackEditorUi.cs
// Purpose: Scrollable per-item stack limit editor shown inside the Stacks phone app
// Author: GTx

#nullable enable

using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
#if IL2CPP
using Il2CppScheduleOne;
using S1TmpFontAsset = Il2CppTMPro.TMP_FontAsset;
using S1TmpTextComponent = Il2CppTMPro.TextMeshProUGUI;
using S1TmpTextAlignment = Il2CppTMPro.TextAlignmentOptions;
using S1TmpInputField = Il2CppTMPro.TMP_InputField;
// The game's typing-state gate component (ScheduleOne.Tools.InputFieldAttachment in MONO) is
// mirrored by Il2CppInterop under the Il2CppScheduleOne.Tools namespace; it sets
// GameInput.IsTyping while an input field is focused, matching the game's own input screens.
using S1InputFieldAttachment = Il2CppScheduleOne.Tools.InputFieldAttachment;
// IL2CPP: the generated UnityEngine.Events.UnityAction is a sealed class that accepts a
// managed System.Action via an Il2CppInterop implicit conversion; method groups and lambdas
// cannot convert to it directly, so delegate values are cached as System.Action.
using S1UnityAction = System.Action;
using S1UnityActionString = System.Action<string>;
#elif MONO
using ScheduleOne;
using S1TmpFontAsset = TMPro.TMP_FontAsset;
using S1TmpTextComponent = TMPro.TextMeshProUGUI;
using S1TmpTextAlignment = TMPro.TextAlignmentOptions;
using S1TmpInputField = TMPro.TMP_InputField;
// The game's typing-state gate component; MONO uses the real game namespace.
using S1InputFieldAttachment = ScheduleOne.Tools.InputFieldAttachment;
// MONO: UnityEngine.Events.UnityAction is a real delegate.
using S1UnityAction = UnityEngine.Events.UnityAction;
using S1UnityActionString = UnityEngine.Events.UnityAction<string>;
#endif
using S1CatalogEntry = S1StackCustomization.Config.StackConfigManager.CatalogEntry;

namespace S1StackCustomization.Phone
{
	/// <summary>
	/// Builds the scrollable per-item stack limit editor inside the Stacks phone app content
	/// root: one row per catalog item (name + ID, editable numeric limit input, "−"/"+" steppers,
	/// Reset), sorted alphabetically by item name. Every committed change saves immediately through
	/// <see cref="Config.StackConfigManager"/>.
	/// </summary>
	/// <remarks>
	/// All Unity work happens on the main thread. Rows are positioned manually with anchors
	/// (no layout groups), so the row width follows the viewport and the layout degrades by
	/// shrinking the name column on narrow canvases. Mouse clicks use <see cref="Button.onClick"/>;
	/// gamepad navigation uses the game's own <see cref="UIContentPanel"/>/<see cref="UISelectable"/>
	/// pattern (the same runtime AddComponent pattern the game uses in its management UI). The
	/// game's <see cref="UISelectable"/>/<see cref="UITrigger"/> UnityEvent fields are plain,
	/// never-initialized fields on runtime-added components, so they are initialized defensively
	/// before any listener is added (see <see cref="CreateButton"/>).
	/// </remarks>
	public sealed class StackEditorUi
	{
		/// <summary>
		/// Name of the editor root GameObject (child of the app content root).
		/// </summary>
		private const string EditorRootName = "S1Stacks_EditorRoot";

		/// <summary>
		/// Name of the scroll rect GameObject.
		/// </summary>
		private const string ScrollRectName = "S1Stacks_ScrollRect";

		/// <summary>
		/// Name of the scroll viewport GameObject.
		/// </summary>
		private const string ViewportName = "S1Stacks_Viewport";

		/// <summary>
		/// Name of the scroll content GameObject that parents the rows.
		/// </summary>
		private const string ContentName = "S1Stacks_Content";

		/// <summary>
		/// Name of each row GameObject.
		/// </summary>
		private const string RowName = "S1Stacks_Row";

		/// <summary>
		/// Name of the row name/ID label GameObject.
		/// </summary>
		private const string RowNameLabelName = "S1Stacks_RowNameLabel";

		/// <summary>
		/// Name of each row editable numeric limit input GameObject.
		/// </summary>
		private const string RowInputName = "S1Stacks_RowInput";

		/// <summary>
		/// Name of each row input field's text child GameObject.
		/// </summary>
		private const string RowInputTextName = "S1Stacks_RowInputText";

		/// <summary>
		/// Height of a single row in pixels.
		/// </summary>
		private const float RowHeight = 72f;

		/// <summary>
		/// Vertical distance between consecutive row tops (row height plus gap).
		/// </summary>
		private const float RowPitch = 76f;

		/// <summary>
		/// Height of the stepper/reset buttons in pixels.
		/// </summary>
		private const float ButtonHeight = 44f;

		/// <summary>
		/// Width of the "−"/"+" stepper buttons in pixels.
		/// </summary>
		private const float StepperButtonWidth = 52f;

		/// <summary>
		/// Width of the Reset button in pixels.
		/// </summary>
		private const float ResetButtonWidth = 96f;

		/// <summary>
		/// Horizontal gap between buttons in the row's right-aligned cluster.
		/// </summary>
		private const float ButtonGap = 6f;

		/// <summary>
		/// Right margin of the button cluster from the row's right edge.
		/// </summary>
		private const float ButtonRightInset = 8f;

		/// <summary>
		/// Width of the row editable numeric limit input region in pixels.
		/// </summary>
		private const float InputFieldWidth = 132f;

		/// <summary>
		/// Maximum number of characters accepted by the row limit input fields.
		/// </summary>
		private const int InputCharacterLimit = 6;

		/// <summary>
		/// Left inset of the row name/ID label region.
		/// </summary>
		private const float NameLeftInset = 12f;

		/// <summary>
		/// Vertical inset of the row labels from the row's top/bottom edges.
		/// </summary>
		private const float LabelVerticalInset = 4f;

		/// <summary>
		/// Font size used for row text.
		/// </summary>
		private const int RowFontSize = 22;

		/// <summary>
		/// Background color of a normal row.
		/// </summary>
		private static readonly Color RowBackgroundColor = new Color(0.13f, 0.13f, 0.15f, 0.92f);

		/// <summary>
		/// Background color of a row whose button is gamepad-selected.
		/// </summary>
		private static readonly Color RowHighlightColor = new Color(0.30f, 0.30f, 0.36f, 1f);

		/// <summary>
		/// Background color of the stepper/reset buttons.
		/// </summary>
		private static readonly Color ButtonBackgroundColor = new Color(0.24f, 0.24f, 0.28f, 1f);

		/// <summary>
		/// Background color of the row limit input fields (slightly lighter than the row so the
		/// editable value reads as an input).
		/// </summary>
		private static readonly Color RowInputBackgroundColor = new Color(0.21f, 0.21f, 0.25f, 1f);

		/// <summary>
		/// The text component kind detected on the cloned icon's label; drives the component type built for row text.
		/// </summary>
		private readonly PhoneLabelTextKind _labelKind;

		/// <summary>
		/// Legacy font reused from the cloned icon's label, when the label uses legacy Text.
		/// </summary>
		private readonly Font? _legacyFont;

		/// <summary>
		/// TMP font asset reused from the cloned icon's label, when the label uses TextMeshPro.
		/// </summary>
		private readonly S1TmpFontAsset? _tmpFont;

		/// <summary>
		/// The game content panel driving gamepad navigation for the rows.
		/// </summary>
		private UIContentPanel? _contentPanel;

		/// <summary>
		/// The scroll rect listing the rows; null when the catalog is empty.
		/// </summary>
		private ScrollRect? _scrollRect;

		/// <summary>
		/// The scroll content transform that parents the rows.
		/// </summary>
		private RectTransform? _scrollContent;

		/// <summary>
		/// Layer used by every GameObject created here (propagated from the app content root).
		/// </summary>
		private int _parentLayer;

		/// <summary>
		/// Initializes the editor with the text styling detected on the cloned phone icon.
		/// </summary>
		/// <param name="labelKind">The text component kind detected on the cloned icon's label.</param>
		/// <param name="legacyFont">Legacy UnityEngine.Font reused from the cloned icon's label when <paramref name="labelKind"/> is Legacy; may be null.</param>
		/// <param name="tmpFont">TMP font asset reused from the cloned icon's label when <paramref name="labelKind"/> is TextMeshPro; may be null.</param>
		public StackEditorUi(PhoneLabelTextKind labelKind, Font? legacyFont, S1TmpFontAsset? tmpFont)
		{
			_labelKind = labelKind;
			_legacyFont = legacyFont;
			_tmpFont = tmpFont;
		}

		/// <summary>
		/// The scroll rect listing the rows; null when the catalog is empty or the build failed.
		/// </summary>
		public ScrollRect? EditorScrollRect => _scrollRect;

		/// <summary>
		/// The game content panel driving gamepad navigation for the rows.
		/// </summary>
		public UIContentPanel? EditorContentPanel => _contentPanel;

		/// <summary>
		/// Builds the editor inside the app content root: a scrollable vertical list with one
		/// row per catalog item, sorted alphabetically by item name (case-insensitive).
		/// </summary>
		/// <param name="parent">The app content root RectTransform.</param>
		/// <param name="topInset">Pixels to inset the editor region from the content root's top edge (clears the app chrome).</param>
		public void Build(RectTransform parent, float topInset)
		{
			try
			{
				if (parent == null)
				{
					MelonLogger.Error("S1StackCustomization: cannot build the stack editor; the content root is missing.");
					return;
				}

				_parentLayer = parent.gameObject.layer;

				List<S1CatalogEntry> entries = new List<S1CatalogEntry>(Config.StackConfigManager.CatalogEntries);
				entries.Sort(CompareEntries);

				GameObject editorRoot = new GameObject(EditorRootName);
				RectTransform rootRect = editorRoot.AddComponent<RectTransform>();
				rootRect.SetParent(parent, false);
				rootRect.anchorMin = Vector2.zero;
				rootRect.anchorMax = Vector2.one;
				rootRect.offsetMin = new Vector2(8f, 8f);
				rootRect.offsetMax = new Vector2(-8f, -topInset);
				rootRect.localRotation = Quaternion.identity;
				rootRect.localScale = Vector3.one;
				editorRoot.layer = _parentLayer;
				_contentPanel = editorRoot.AddComponent<UIContentPanel>();

				if (entries.Count == 0)
				{
					BuildEmptyState(rootRect);
					MelonLogger.Warning("S1StackCustomization: the stack editor has no items to show (catalog is empty).");
					return;
				}

				BuildScrollStructure(rootRect, entries.Count);
				for (int i = 0; i < entries.Count; i++)
				{
					BuildRow(entries[i], i);
				}

				MelonLogger.Msg($"S1StackCustomization: stack editor built with {entries.Count} item rows.");
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error building the stack editor: {ex}");
			}
		}

		/// <summary>
		/// Registers the editor's content panel and scroll rect with the game screen so gamepad
		/// navigation and axis scrolling work while the app is open. Safe to call on every open.
		/// </summary>
		/// <param name="screen">The game screen component active while the app is open; null-safe (logs a warning and skips).</param>
		public void AttachToScreen(UIScreen? screen)
		{
			try
			{
				if (screen == null || _contentPanel == null || _scrollRect == null)
				{
					MelonLogger.Warning("S1StackCustomization: cannot attach the stack editor to the game screen; editor components are missing.");
					return;
				}

				// Mirrors the game's ItemSelector.Open pattern: register the panel with the screen,
				// select it, and expose the scroll rect for gamepad axis scrolling.
				screen.AddPanel(_contentPanel);
				screen.SetCurrentSelectedPanel(_contentPanel, null, scrollToChild: true, allowReselect: true);
				screen.ChangeActiveScrollRect(_scrollRect);
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error attaching the stack editor to the game screen: {ex}");
			}
		}

		/// <summary>
		/// Compares two catalog entries alphabetically by item name (case-insensitive).
		/// </summary>
		/// <param name="a">First entry.</param>
		/// <param name="b">Second entry.</param>
		/// <returns>Negative, zero, or positive per <see cref="string.Compare(string, string, StringComparison)"/>.</returns>
		private static int CompareEntries(S1CatalogEntry a, S1CatalogEntry b)
		{
			return string.Compare(a.ItemName, b.ItemName, StringComparison.OrdinalIgnoreCase);
		}

		/// <summary>
		/// Builds the scroll rect, masked viewport, and content container for the rows.
		/// </summary>
		/// <param name="editorRoot">The editor root RectTransform.</param>
		/// <param name="rowCount">Number of rows to fit into the content height.</param>
		private void BuildScrollStructure(RectTransform editorRoot, int rowCount)
		{
			GameObject scrollObject = new GameObject(ScrollRectName);
			RectTransform scrollRectTransform = scrollObject.AddComponent<RectTransform>();
			scrollRectTransform.SetParent(editorRoot, false);
			ConfigureFullStretch(scrollRectTransform);
			scrollObject.layer = _parentLayer;
			_scrollRect = scrollObject.AddComponent<ScrollRect>();
			_scrollRect.horizontal = false;
			_scrollRect.vertical = true;

			GameObject viewportObject = new GameObject(ViewportName);
			RectTransform viewportRect = viewportObject.AddComponent<RectTransform>();
			viewportRect.SetParent(scrollRectTransform, false);
			ConfigureFullStretch(viewportRect);
			viewportObject.layer = _parentLayer;
			viewportObject.AddComponent<RectMask2D>();
			_scrollRect.viewport = viewportObject.GetComponent<RectTransform>();

			GameObject contentObject = new GameObject(ContentName);
			RectTransform contentRect = contentObject.AddComponent<RectTransform>();
			contentRect.SetParent(viewportRect, false);
			contentRect.anchorMin = new Vector2(0f, 1f);
			contentRect.anchorMax = new Vector2(1f, 1f);
			contentRect.pivot = new Vector2(0.5f, 1f);
			contentRect.sizeDelta = new Vector2(0f, rowCount * RowPitch);
			contentRect.localRotation = Quaternion.identity;
			contentRect.localScale = Vector3.one;
			contentObject.layer = _parentLayer;
			_scrollContent = contentRect;
			_scrollRect.content = contentRect;
		}

		/// <summary>
		/// Builds one row: name/ID label, editable numeric limit input field, "−"/"+" steppers,
		/// and a Reset button.
		/// </summary>
		/// <param name="entry">The catalog entry to represent.</param>
		/// <param name="index">Zero-based row index (top to bottom).</param>
		private void BuildRow(S1CatalogEntry entry, int index)
		{
			GameObject rowObject = new GameObject(RowName);
			RectTransform rowRect = rowObject.AddComponent<RectTransform>();
			rowRect.SetParent(_scrollContent, false);
			rowRect.anchorMin = new Vector2(0f, 1f);
			rowRect.anchorMax = new Vector2(1f, 1f);
			rowRect.pivot = new Vector2(0.5f, 1f);
			rowRect.sizeDelta = new Vector2(0f, RowHeight);
			rowRect.anchoredPosition = new Vector2(0f, -index * RowPitch);
			rowRect.localRotation = Quaternion.identity;
			rowRect.localScale = Vector3.one;
			rowObject.layer = _parentLayer;

			EditorRow row = new EditorRow(entry.ItemId);

			Image rowBackground = rowObject.AddComponent<Image>();
			rowBackground.color = RowBackgroundColor;
			// Raycast target enabled so wheel/drag scrolling works over row middles: the event
			// system bubbles drag/scroll events from the hit graphic up the transform chain to the
			// ScrollRect on the scroll object. Buttons are later siblings and still receive clicks.
			rowBackground.raycastTarget = true;
			row.RowBackground = rowBackground;

			// Cached delegate values keep the IL2CPP UnityAction wrappers (and their managed
			// targets) alive for the lifetime of the row.
			row.MinusHandler = () => HandleActivation(row, EditorAction.Decrease);
			row.PlusHandler = () => HandleActivation(row, EditorAction.Increase);
			row.ResetHandler = () => HandleActivation(row, EditorAction.Reset);
			row.SelectedHandler = () => SetRowHighlight(row, true);
			row.DeselectedHandler = () => SetRowHighlight(row, false);
			row.InputCommitHandler = value => HandleInputCommit(row, value);

			Component limitInput = CreateRowInputField(rowRect, RowInputName, GetRowLimit(row).ToString(), row.InputCommitHandler);
			RectTransform inputRect = (RectTransform)limitInput.transform;
			inputRect.anchorMin = new Vector2(1f, 0.5f);
			inputRect.anchorMax = new Vector2(1f, 0.5f);
			inputRect.pivot = new Vector2(1f, 0.5f);
			inputRect.sizeDelta = new Vector2(InputFieldWidth, ButtonHeight);
			inputRect.anchoredPosition = new Vector2(-(ButtonClusterWidth + ButtonGap), 0f);
			inputRect.localRotation = Quaternion.identity;
			inputRect.localScale = Vector3.one;
			row.LimitInput = limitInput;

			Component nameText = CreateRowText(rowRect, RowNameLabelName, FormatNameLabel(entry), RowFontSize, TextAnchor.MiddleLeft, S1TmpTextAlignment.Left);
			RectTransform nameRect = (RectTransform)nameText.transform;
			nameRect.anchorMin = new Vector2(0f, 0f);
			nameRect.anchorMax = new Vector2(1f, 1f);
			nameRect.pivot = new Vector2(0.5f, 0.5f);
			nameRect.offsetMin = new Vector2(NameLeftInset, LabelVerticalInset);
			nameRect.offsetMax = new Vector2(-(ButtonClusterWidth + ButtonGap + InputFieldWidth + 8f), -LabelVerticalInset);
			nameRect.localRotation = Quaternion.identity;
			nameRect.localScale = Vector3.one;

			UISelectable minusSelectable = CreateButton(rowRect, "S1Stacks_ButtonMinus", "-", StepperButtonWidth, -ButtonRightInset, row.MinusHandler);
			UISelectable plusSelectable = CreateButton(rowRect, "S1Stacks_ButtonPlus", "+", StepperButtonWidth, -(ButtonRightInset + StepperButtonWidth + ButtonGap), row.PlusHandler);
			UISelectable resetSelectable = CreateButton(rowRect, "S1Stacks_ButtonReset", "Reset", ResetButtonWidth, -(ButtonRightInset + StepperButtonWidth + ButtonGap + StepperButtonWidth + ButtonGap), row.ResetHandler);

			WireSelectionHighlight(minusSelectable, row);
			WireSelectionHighlight(plusSelectable, row);
			WireSelectionHighlight(resetSelectable, row);
		}

		/// <summary>
		/// Total width of the right-aligned button cluster (plus the gap before the limit label).
		/// </summary>
		private static float ButtonClusterWidth => ButtonRightInset + StepperButtonWidth + ButtonGap + StepperButtonWidth + ButtonGap + ResetButtonWidth;

		/// <summary>
		/// Builds a single stepper/reset button with its label, click listener, and gamepad
		/// selectable, and registers the selectable with the editor content panel.
		/// </summary>
		/// <param name="rowRect">The row RectTransform to parent into.</param>
		/// <param name="objectName">GameObject name.</param>
		/// <param name="label">Button label text.</param>
		/// <param name="width">Button width in pixels.</param>
		/// <param name="rightOffset">Anchored X offset of the button's right edge from the row's right edge.</param>
		/// <param name="handler">The activation handler invoked by both mouse click and gamepad trigger.</param>
		/// <returns>The created UISelectable (already registered with the content panel).</returns>
		private UISelectable CreateButton(RectTransform rowRect, string objectName, string label, float width, float rightOffset, S1UnityAction handler)
		{
			GameObject buttonObject = new GameObject(objectName);
			RectTransform rect = buttonObject.AddComponent<RectTransform>();
			rect.SetParent(rowRect, false);
			rect.anchorMin = new Vector2(1f, 0.5f);
			rect.anchorMax = new Vector2(1f, 0.5f);
			rect.pivot = new Vector2(1f, 0.5f);
			rect.sizeDelta = new Vector2(width, ButtonHeight);
			rect.anchoredPosition = new Vector2(rightOffset, 0f);
			rect.localRotation = Quaternion.identity;
			rect.localScale = Vector3.one;
			buttonObject.layer = _parentLayer;

			Image buttonImage = buttonObject.AddComponent<Image>();
			buttonImage.color = ButtonBackgroundColor;

			Button button = buttonObject.AddComponent<Button>();
			button.onClick.AddListener(handler);

			// UISelectable derives from UITrigger, which requires a UnityEngine.UI.Selectable on
			// the same GameObject; the Button added above satisfies that requirement.
			UISelectable selectable = buttonObject.AddComponent<UISelectable>();

			// The game's UISelectable/UITrigger UnityEvent fields are plain, never-initialized
			// fields (neither Awake assigns them), so runtime-added components carry null events
			// on both runtimes; initialize them before adding any listener.
			if (selectable.OnTrigger == null)
			{
				selectable.OnTrigger = new UnityEngine.Events.UnityEvent();
			}

			if (selectable.OnSelected == null)
			{
				selectable.OnSelected = new UnityEngine.Events.UnityEvent();
			}

			if (selectable.OnDeselected == null)
			{
				selectable.OnDeselected = new UnityEngine.Events.UnityEvent();
			}

			if (_contentPanel != null)
			{
				_contentPanel.AddSelectable(selectable);
			}

			// Gamepad submit fires UITrigger.OnTrigger; mouse click fires Button.onClick. Both are
			// wired and de-duplicated per frame in HandleActivation.
			selectable.OnTrigger.AddListener(handler);

			Component labelText = CreateRowText(buttonObject.transform, "S1Stacks_ButtonLabel", label, RowFontSize, TextAnchor.MiddleCenter, S1TmpTextAlignment.Center);
			RectTransform labelRect = (RectTransform)labelText.transform;
			labelRect.anchorMin = Vector2.zero;
			labelRect.anchorMax = Vector2.one;
			labelRect.pivot = new Vector2(0.5f, 0.5f);
			labelRect.offsetMin = Vector2.zero;
			labelRect.offsetMax = Vector2.zero;
			labelRect.localRotation = Quaternion.identity;
			labelRect.localScale = Vector3.one;

			return selectable;
		}

		/// <summary>
		/// Wires the gamepad selection highlight listeners for one row button.
		/// </summary>
		/// <param name="selectable">The button's UISelectable.</param>
		/// <param name="row">The owning row context.</param>
		private static void WireSelectionHighlight(UISelectable selectable, EditorRow row)
		{
			if (selectable == null)
			{
				return;
			}

			if (row.SelectedHandler != null)
			{
				selectable.OnSelected.AddListener(row.SelectedHandler);
			}

			if (row.DeselectedHandler != null)
			{
				selectable.OnDeselected.AddListener(row.DeselectedHandler);
			}
		}

		/// <summary>
		/// Builds one row's editable numeric limit input field (TMP_InputField or legacy
		/// UnityEngine.UI.InputField, per the detected label kind) with its text child component,
		/// integer content type, small character limit, commit listeners (onSubmit + onEndEdit),
		/// and the game's <c>InputFieldAttachment</c> typing-state gate (so exit keys do not
		/// close the app while the field is focused, matching the game's own input screens).
		/// </summary>
		/// <param name="rowRect">The row RectTransform to parent into.</param>
		/// <param name="objectName">GameObject name.</param>
		/// <param name="initialText">Initial field text (the current effective limit).</param>
		/// <param name="handler">The commit handler invoked with the field text on submit/end-edit.</param>
		/// <returns>The created input component: legacy InputField or TMP_InputField, per the detected kind.</returns>
		private Component CreateRowInputField(RectTransform rowRect, string objectName, string initialText, S1UnityActionString handler)
		{
			GameObject inputObject = new GameObject(objectName);
			RectTransform rect = inputObject.AddComponent<RectTransform>();
			rect.SetParent(rowRect, false);
			inputObject.layer = _parentLayer;

			Image background = inputObject.AddComponent<Image>();
			background.color = RowInputBackgroundColor;

			Component inputComponent;
			if (_labelKind == PhoneLabelTextKind.TextMeshPro)
			{
				S1TmpInputField tmpInput = inputObject.AddComponent<S1TmpInputField>();
				tmpInput.contentType = S1TmpInputField.ContentType.IntegerNumber;
				tmpInput.characterLimit = InputCharacterLimit;
				tmpInput.textComponent = (S1TmpTextComponent)CreateInputTextChild(inputObject.transform, RowInputTextName);
				tmpInput.SetTextWithoutNotify(initialText);
				inputComponent = tmpInput;
			}
			else
			{
				InputField legacyInput = inputObject.AddComponent<InputField>();
				legacyInput.contentType = InputField.ContentType.IntegerNumber;
				legacyInput.characterLimit = InputCharacterLimit;
				legacyInput.textComponent = (Text)CreateInputTextChild(inputObject.transform, RowInputTextName);
				legacyInput.SetTextWithoutNotify(initialText);
				inputComponent = legacyInput;
			}

			AddInputCommitListeners(inputComponent, handler);

			// Typing-state parity with the game's own input screens: the game gates exit-key
			// dispatch on GameInput.IsTyping, and its input fields carry this component, which
			// self-wires in Awake via GetComponent on this GameObject (so the input component
			// above must exist first). It sets GameInput.IsTyping while focused (non-gamepad
			// devices only) and clears it on end-edit/disable/destroy, so Escape while typing
			// does not close the Stacks app mid-edit, matching the game's behavior.
			inputObject.AddComponent<S1InputFieldAttachment>();

			return inputComponent;
		}

		/// <summary>
		/// Wires the commit listeners (onSubmit + onEndEdit) on a row limit input field,
		/// initializing the event fields defensively first: the referenced uGUI/TMPro assemblies
		/// initialize their events in the component constructor, but runtime-added components may
		/// differ per runtime, and assigning a fresh event is safe either way.
		/// </summary>
		/// <param name="input">The input component created by <see cref="CreateRowInputField"/>.</param>
		/// <param name="handler">The commit handler invoked with the field text.</param>
		private static void AddInputCommitListeners(Component input, S1UnityActionString handler)
		{
			if (input is InputField legacyInput)
			{
				if (legacyInput.onSubmit == null)
				{
					legacyInput.onSubmit = new InputField.SubmitEvent();
				}

				if (legacyInput.onEndEdit == null)
				{
					legacyInput.onEndEdit = new InputField.EndEditEvent();
				}

				legacyInput.onSubmit.AddListener(handler);
				legacyInput.onEndEdit.AddListener(handler);
			}
			else if (input is S1TmpInputField tmpInput)
			{
				if (tmpInput.onSubmit == null)
				{
					tmpInput.onSubmit = new S1TmpInputField.SubmitEvent();
				}

				if (tmpInput.onEndEdit == null)
				{
					tmpInput.onEndEdit = new S1TmpInputField.SubmitEvent();
				}

				tmpInput.onSubmit.AddListener(handler);
				tmpInput.onEndEdit.AddListener(handler);
			}
		}

		/// <summary>
		/// Creates the text child component that renders an input field's value (legacy Text or TMP
		/// TextMeshProUGUI, per the detected label kind), using the font reused from the cloned
		/// icon's label. The input field components carry no font/fontSize of their own; they render
		/// through their assigned text component.
		/// </summary>
		/// <param name="parent">Parent transform (the input field GameObject's transform).</param>
		/// <param name="objectName">GameObject name.</param>
		/// <returns>The created text component: legacy Text or TMP TextMeshProUGUI, per the detected kind.</returns>
		private Component CreateInputTextChild(Transform parent, string objectName)
		{
			GameObject textObject = new GameObject(objectName);
			RectTransform rect = textObject.AddComponent<RectTransform>();
			rect.SetParent(parent, false);
			rect.anchorMin = Vector2.zero;
			rect.anchorMax = Vector2.one;
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.offsetMin = Vector2.zero;
			rect.offsetMax = Vector2.zero;
			textObject.layer = _parentLayer;

			if (_labelKind == PhoneLabelTextKind.TextMeshPro)
			{
				S1TmpTextComponent tmpText = textObject.AddComponent<S1TmpTextComponent>();
				tmpText.alignment = S1TmpTextAlignment.Center;
				tmpText.color = Color.white;
				tmpText.fontSize = RowFontSize;
				if (_tmpFont != null)
				{
					tmpText.font = _tmpFont;
				}

				return tmpText;
			}

			Text legacyText = textObject.AddComponent<Text>();
			legacyText.alignment = TextAnchor.MiddleCenter;
			legacyText.color = Color.white;
			legacyText.fontSize = RowFontSize;
			legacyText.horizontalOverflow = HorizontalWrapMode.Overflow;
			legacyText.verticalOverflow = VerticalWrapMode.Truncate;
			if (_legacyFont != null)
			{
				legacyText.font = _legacyFont;
			}

			return legacyText;
		}

		/// <summary>
		/// Commits a row activation: guards against duplicate same-frame dispatch (Button.onClick
		/// and UISelectable.OnTrigger can both fire for one physical press), applies the change
		/// through the config manager, and refreshes the row's limit label.
		/// </summary>
		/// <param name="row">The owning row context.</param>
		/// <param name="action">The requested action.</param>
		private void HandleActivation(EditorRow row, EditorAction action)
		{
			try
			{
				int frame = Time.frameCount;
				if (row.LastActivationFrame == frame)
				{
					return;
				}

				row.LastActivationFrame = frame;

				switch (action)
				{
					case EditorAction.Decrease:
						Config.StackConfigManager.SetStackLimit(row.ItemId, Math.Max(1, GetRowLimit(row) - 1));
						break;
					case EditorAction.Increase:
						Config.StackConfigManager.SetStackLimit(row.ItemId, GetRowLimit(row) + 1);
						break;
					case EditorAction.Reset:
						Config.StackConfigManager.ResetToDefault(row.ItemId);
						break;
				}

				RefreshRowLimitLabel(row);
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error applying stack limit change for '{row.ItemId}': {ex}");
			}
		}

		/// <summary>
		/// Commits a typed value from a row limit input field (onSubmit or onEndEdit): parses the
		/// field text, requires at least 1, and commits through the config manager (save-on-change,
		/// live-apply). Redundant saves are skipped when the parsed value equals the current
		/// effective limit; invalid or empty input reverts the field text to the current effective
		/// value so the UI never shows an invalid state.
		/// </summary>
		/// <param name="row">The owning row context.</param>
		/// <param name="value">The field text submitted by the input field.</param>
		private void HandleInputCommit(EditorRow row, string value)
		{
			try
			{
				int current = GetRowLimit(row);
				if (int.TryParse(value, out int parsed) && parsed >= 1)
				{
					if (parsed != current)
					{
						Config.StackConfigManager.SetStackLimit(row.ItemId, parsed);
					}

					SetInputText(row.LimitInput, GetRowLimit(row).ToString());
				}
				else
				{
					SetInputText(row.LimitInput, current.ToString());
				}
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error committing the typed stack limit for '{row.ItemId}': {ex}");
			}
		}

		/// <summary>
		/// Tints the row background while one of its buttons is gamepad-selected.
		/// </summary>
		/// <param name="row">The owning row context.</param>
		/// <param name="highlighted">True to highlight, false to restore.</param>
		private static void SetRowHighlight(EditorRow row, bool highlighted)
		{
			try
			{
				if (row.RowBackground != null)
				{
					row.RowBackground.color = highlighted ? RowHighlightColor : RowBackgroundColor;
				}
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error highlighting row '{row.ItemId}': {ex}");
			}
		}

		/// <summary>
		/// Refreshes the row's limit input field text from the live configuration state, without
		/// re-triggering its commit events.
		/// </summary>
		/// <param name="row">The owning row context.</param>
		private void RefreshRowLimitLabel(EditorRow row)
		{
			try
			{
				SetInputText(row.LimitInput, GetRowLimit(row).ToString());
			}
			catch (Exception ex)
			{
				MelonLogger.Error($"S1StackCustomization: error refreshing the limit input for '{row.ItemId}': {ex}");
			}
		}

		/// <summary>
		/// Gets the currently effective stack limit for a row: the configured custom limit,
		/// otherwise the catalog game default, otherwise 1.
		/// </summary>
		/// <param name="row">The owning row context.</param>
		/// <returns>The effective stack limit.</returns>
		private static int GetRowLimit(EditorRow row)
		{
			if (Config.StackConfigManager.CustomStackLimits.TryGetValue(row.ItemId, out int configured))
			{
				return configured;
			}

			return Config.StackConfigManager.TryGetGameDefault(row.ItemId, out int gameDefault) ? gameDefault : 1;
		}

		/// <summary>
		/// Builds the centered empty-state label shown when the catalog has no items.
		/// </summary>
		/// <param name="editorRoot">The editor root RectTransform.</param>
		private void BuildEmptyState(RectTransform editorRoot)
		{
			Component emptyText = CreateRowText(editorRoot, "S1Stacks_EmptyLabel", "No storable items discovered.", RowFontSize, TextAnchor.MiddleCenter, S1TmpTextAlignment.Center);
			RectTransform rect = (RectTransform)emptyText.transform;
			rect.anchorMin = new Vector2(0.5f, 0.5f);
			rect.anchorMax = new Vector2(0.5f, 0.5f);
			rect.pivot = new Vector2(0.5f, 0.5f);
			rect.sizeDelta = new Vector2(600f, 80f);
			rect.anchoredPosition = Vector2.zero;
			rect.localRotation = Quaternion.identity;
			rect.localScale = Vector3.one;
		}

		/// <summary>
		/// Formats the row's name/ID label text.
		/// </summary>
		/// <param name="entry">The catalog entry.</param>
		/// <returns>The formatted label text.</returns>
		private static string FormatNameLabel(S1CatalogEntry entry)
		{
			return $"{entry.ItemName} ({entry.ItemId})";
		}

		/// <summary>
		/// Sets the text of a row text component created by <see cref="CreateRowText"/>.
		/// </summary>
		/// <param name="component">The text component (legacy Text or TMP TextMeshProUGUI); null-safe.</param>
		/// <param name="value">The new text.</param>
		private static void SetText(Component? component, string value)
		{
			if (component is Text legacyText)
			{
				legacyText.text = value;
			}
			else if (component is S1TmpTextComponent tmpText)
			{
				tmpText.text = value;
			}
		}

		/// <summary>
		/// Sets the text of a row limit input field created by <see cref="CreateRowInputField"/>
		/// without re-triggering its commit events (the game's SetTextWithoutNotify idiom, as used
		/// by AmountSelector/LaunderingInterface).
		/// </summary>
		/// <param name="component">The input component (legacy InputField or TMP_InputField); null-safe.</param>
		/// <param name="value">The new field text.</param>
		private static void SetInputText(Component? component, string value)
		{
			if (component is InputField legacyInput)
			{
				legacyInput.SetTextWithoutNotify(value);
			}
			else if (component is S1TmpInputField tmpInput)
			{
				tmpInput.SetTextWithoutNotify(value);
			}
		}

		/// <summary>
		/// Creates a text element (legacy Text or TMP TextMeshProUGUI, per the detected label kind)
		/// parented to the given transform, using the font reused from the cloned icon's label.
		/// </summary>
		/// <param name="parent">Parent transform.</param>
		/// <param name="objectName">GameObject name.</param>
		/// <param name="text">Initial text.</param>
		/// <param name="fontSize">Font size.</param>
		/// <param name="legacyAlignment">Alignment for legacy Text components.</param>
		/// <param name="tmpAlignment">Alignment for TMP text components.</param>
		/// <returns>The created text component: legacy Text or TMP TextMeshProUGUI, per the detected kind.</returns>
		private Component CreateRowText(Transform parent, string objectName, string text, int fontSize, TextAnchor legacyAlignment, S1TmpTextAlignment tmpAlignment)
		{
			GameObject labelObject = new GameObject(objectName);
			RectTransform rect = labelObject.AddComponent<RectTransform>();
			rect.SetParent(parent, false);
			labelObject.layer = _parentLayer;

			if (_labelKind == PhoneLabelTextKind.TextMeshPro)
			{
				S1TmpTextComponent tmpLabel = labelObject.AddComponent<S1TmpTextComponent>();
				tmpLabel.text = text;
				tmpLabel.fontSize = fontSize;
				tmpLabel.alignment = tmpAlignment;
				tmpLabel.color = Color.white;
				// TMP wraps text by default; the legacy enableWordWrapping setter is obsolete in
				// the IL2CPP mirror assemblies, so wrapping is left at the component default here.
				if (_tmpFont != null)
				{
					tmpLabel.font = _tmpFont;
				}

				return tmpLabel;
			}

			Text legacyLabel = labelObject.AddComponent<Text>();
			legacyLabel.text = text;
			legacyLabel.fontSize = fontSize;
			legacyLabel.alignment = legacyAlignment;
			legacyLabel.color = Color.white;
			legacyLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
			legacyLabel.verticalOverflow = VerticalWrapMode.Truncate;
			if (_legacyFont != null)
			{
				legacyLabel.font = _legacyFont;
			}

			return legacyLabel;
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

		/// <summary>
		/// The per-row state: item ID, cached delegate values, gamepad highlight state, and the
		/// editable numeric limit input component.
		/// </summary>
		private sealed class EditorRow
		{
			/// <summary>
			/// Initializes the row context.
			/// </summary>
			/// <param name="itemId">The item ID (configuration key).</param>
			public EditorRow(string itemId)
			{
				ItemId = itemId;
				LastActivationFrame = -1;
			}

			/// <summary>
			/// The item ID (configuration key).
			/// </summary>
			public readonly string ItemId;

			/// <summary>
			/// Cached "−" activation delegate (kept alive for the row's lifetime).
			/// </summary>
			public S1UnityAction? MinusHandler;

			/// <summary>
			/// Cached "+" activation delegate (kept alive for the row's lifetime).
			/// </summary>
			public S1UnityAction? PlusHandler;

			/// <summary>
			/// Cached Reset activation delegate (kept alive for the row's lifetime).
			/// </summary>
			public S1UnityAction? ResetHandler;

			/// <summary>
			/// Cached gamepad selection highlight delegate (kept alive for the row's lifetime).
			/// </summary>
			public S1UnityAction? SelectedHandler;

			/// <summary>
			/// Cached gamepad deselection highlight delegate (kept alive for the row's lifetime).
			/// </summary>
			public S1UnityAction? DeselectedHandler;

			/// <summary>
			/// Cached input commit delegate (kept alive for the row's lifetime).
			/// </summary>
			public S1UnityActionString? InputCommitHandler;

			/// <summary>
			/// Frame count of the last committed activation (duplicate-dispatch guard).
			/// </summary>
			public int LastActivationFrame;

			/// <summary>
			/// The row's editable numeric limit input component (legacy InputField or TMP_InputField).
			/// </summary>
			public Component? LimitInput;

			/// <summary>
			/// The row background image (gamepad selection highlight target).
			/// </summary>
			public Image? RowBackground;
		}

		/// <summary>
		/// The activation a row button requests.
		/// </summary>
		private enum EditorAction
		{
			/// <summary>Decrease the stack limit (clamped at 1).</summary>
			Decrease,

			/// <summary>Increase the stack limit.</summary>
			Increase,

			/// <summary>Restore the game-default stack limit.</summary>
			Reset,
		}
	}
}