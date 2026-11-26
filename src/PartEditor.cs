using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ModLoader;
using SFS.Builds;
using SFS.Input;
using SFS.Parts;
using SFS.Parts.Modules;
using UnityEngine;
using Input = UnityEngine.Input;
using NativeUI = SFS.UI.ModGUI;

namespace LocalPartEditor
{
    public sealed class PartEditorMod : Mod
    {
        public override string ModNameID { get { return "LocalPartEditor"; } }
        public override string DisplayName { get { return "SFS Part Editor"; } }
        public override string Author { get { return "nikadxxdxgod"; } }
        public override string MinimumGameVersionNecessary { get { return "1.6.00.16"; } }
        public override string ModVersion { get { return "1.2.0"; } }
        public override string Description
        {
            get { return "Select a placed part, then press F6 or the Part Editor button (top right) to edit position, scale and angle. Supports native Undo/Redo. No UITools required."; }
        }

        public override void Load()
        {
            if (EditorWindow.Instance != null) return;
            // The game uses its own touch routing. Guard it as well as keyboard shortcuts.
            Harmony harmony = new Harmony("local.sfs.parteditor");
            try
            {
                MethodInfo prefix = typeof(EditorWindow).GetMethod("AllowGameInput");
                string[] guarded = { "ProcessInput", "SFS.Input.I_Touchable.OnInputStart",
                    "SFS.Input.I_Touchable.OnInputStay", "SFS.Input.I_Touchable.OnInputEnd",
                    "SFS.Input.I_Touchable.OnTouchLongClick", "SFS.Input.I_Touchable.OnNotStationary",
                    "SFS.Input.I_Touchable.OnDrag", "SFS.Input.I_Touchable.OnZoom" };
                foreach (string name in guarded)
                {
                    MethodInfo method = AccessTools.Method(typeof(Screen_Game), name);
                    if (method == null) throw new MissingMethodException(typeof(Screen_Game).FullName, name);
                    harmony.Patch(method, prefix: new HarmonyMethod(prefix));
                }
                var host = new GameObject("Local SFS Part Editor");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<EditorWindow>();
                Debug.Log("[LocalPartEditor] Loaded " + ModVersion + ". Press F6 in the build screen.");
            }
            catch
            {
                harmony.UnpatchSelf();
                throw;
            }
        }
    }

    public sealed class EditorWindow : MonoBehaviour
    {
        public static EditorWindow Instance;
        private bool visible;
        private GameObject uiHolder;
        private NativeUI.Window nativeWindow;
        private NativeUI.TextInput[] inputs;
        private NativeUI.Label partLabel, countLabel, statusLabel;
        private NativeUI.Button previousButton, nextButton;
        private bool creatingUI;
        private Part target;
        private Part[] selection = new Part[0];
        private string[] fields = new string[5];
        private string status = "Select a placed part in the builder.";
        private bool failed;
        private bool pointerCaptured;
        private bool closePending;
        private GameObject topButton;
        private BuildManager topButtonFor;
        private int topButtonTries;
        private float nextTopButtonTry;

        private void Awake() { Instance = this; }
        private void OnDestroy()
        {
            if (uiHolder != null) Destroy(uiHolder);
            if (topButton != null) Destroy(topButton);
            if (Instance == this) Instance = null;
        }

        // While the editor is open, native build shortcuts cannot act on text input.
        // Pointer gestures beginning on the window stay captured until mouse release.
        public static bool AllowGameInput(Screen_Game __instance, MethodBase __originalMethod)
        {
            EditorWindow editor = Instance;
            BuildManager manager = BuildManager.main;
            if (editor == null || manager == null || __instance != manager.build_Input) return true;
            if (__originalMethod.Name == "ProcessInput") return !editor.visible;
            bool over = editor.PointerOverUI();
            if (over && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)))
                editor.pointerCaptured = true;
            // Let a drag that began on the build grid finish, even if it passes over the UI.
            if (__originalMethod.Name.EndsWith("OnInputEnd")) return !editor.pointerCaptured;
            return !editor.pointerCaptured && !over;
        }

        private bool PointerOverUI()
        {
            if (BuildManager.main == null || !visible || nativeWindow == null || uiHolder == null) return false;
            Canvas canvas = nativeWindow.rectTransform.GetComponentInParent<Canvas>();
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint(nativeWindow.rectTransform, Input.mousePosition, camera);
        }

        private void Update()
        {
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1)
                && !Input.GetMouseButtonUp(0) && !Input.GetMouseButtonUp(1))
            {
                pointerCaptured = false;
                if (closePending) { SetVisible(false); closePending = false; }
            }
            BuildManager manager = BuildManager.main;
            if (manager == null || manager.buildGrid == null)
            {
                SetVisible(false);
                target = null;
                selection = new Part[0];
                return;
            }
            EnsureTopButton(manager);
            if (Input.GetKeyDown(KeyCode.F6) && !Input.GetMouseButton(0) && !Input.GetMouseButton(1))
                Toggle();
            Part[] latest = manager.buildGrid.GetSelectedParts().Where(p => p != null && p.orientation != null)
                .OrderBy(p => p.GetInstanceID()).ToArray();
            if (!selection.SequenceEqual(latest))
            {
                selection = latest;
                if (target == null || !selection.Contains(target)) target = selection.FirstOrDefault();
                RefreshFields();
            }
            if (visible) SyncLabels();
        }

        private void Toggle()
        {
            SetVisible(!visible);
            closePending = false;
            RefreshFields();
        }

        // A "Part Editor" button in the build screen's top-right row (New / Save / Load / Share / Launch).
        // It is a copy of one of the game's own buttons, so it looks the same; only its text and click change.
        private void EnsureTopButton(BuildManager manager)
        {
            if (topButtonFor != manager)                     // a new build scene
            {
                topButtonFor = manager;
                topButton = null;
                topButtonTries = 0;
                nextTopButtonTry = 0f;
            }
            // The row may still be loading or hidden at first, so look again every 0.5 s for up to 20 s.
            if (topButton != null || topButtonTries >= 40 || Time.unscaledTime < nextTopButtonTry) return;
            topButtonTries++;
            nextTopButtonTry = Time.unscaledTime + 0.5f;
            try
            {
                SFS.UI.IconButton template = FindTopTemplate();
                if (template == null)
                {
                    if (topButtonTries == 40)
                        Debug.Log("[LocalPartEditor] Top button: the top-right button row was not found. F6 still works.");
                    return;
                }
                Transform row = template.transform.parent;
                GameObject copy = Instantiate(template.gameObject, row, false);
                copy.name = "Part Editor";
                // The game's translation component would put the original label back.
                foreach (var selector in copy.GetComponentsInChildren<SFS.Translations.TranslationSelector>(true))
                    DestroyImmediate(selector);
                SFS.UI.IconButton iconButton = copy.GetComponent<SFS.UI.IconButton>();
                SFS.UI.Button button = copy.GetComponent<SFS.UI.Button>();
                // Drop the copied scene actions of the original button; keep only ours.
                button.clickEvent = new SFS.UI.ClickUnityEvent();
                button.holdEvent = new SFS.UI.HoldUnityEvent();
                button.onClick = new OptionalDelegate<OnInputEndData>();
                button.onClick += (Action)Toggle;
                iconButton.Text = "Part Editor";
                if (iconButton.icon != null) iconButton.icon.gameObject.SetActive(false);
                copy.transform.SetSiblingIndex(0);
                copy.SetActive(true);
                UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild((RectTransform)row);
                topButton = copy;
                Debug.Log("[LocalPartEditor] Top button added to '" + row.name + "' (copy of '" + template.name
                    + "'). Children: " + DescribeChildren(row));
                StartCoroutine(ReportTopButton());
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);        // F6 still works without the button
                topButton = null;
                topButtonTries = 40;           // do not repeat a failing copy
            }
        }

        // The game's buttons in the "Top Right" row of a loaded scene, also while the row is inactive.
        private static SFS.UI.IconButton FindTopTemplate()
        {
            string[] preferred = { "Load", "Save", "New", "Share", "Launch" };
            SFS.UI.IconButton best = null;
            int bestRank = preferred.Length;
            foreach (SFS.UI.IconButton candidate in Resources.FindObjectsOfTypeAll<SFS.UI.IconButton>())
            {
                if (candidate == null || !candidate.gameObject.scene.IsValid()) continue;   // skip prefabs
                Transform parent = candidate.transform.parent;
                if (parent == null || parent.name != "Top Right") continue;
                int rank = Array.IndexOf(preferred, candidate.name);
                if (rank >= 0 && rank < bestRank) { best = candidate; bestRank = rank; }
            }
            return best;
        }

        private static string DescribeChildren(Transform row)
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (Transform child in row)
                parts.Add(child.name + (child.gameObject.activeSelf ? "" : " (hidden)"));
            return string.Join(", ", parts.ToArray());
        }

        // One log line after the layout has run, to tell "not created" from "created but not visible".
        private System.Collections.IEnumerator ReportTopButton()
        {
            yield return new WaitForSecondsRealtime(2f);
            if (topButton == null) { Debug.Log("[LocalPartEditor] Top button was removed."); yield break; }
            var rect = (RectTransform)topButton.transform;
            Debug.Log("[LocalPartEditor] Top button: visible=" + topButton.activeInHierarchy + " size=" + rect.rect.size
                + " screen=" + RectTransformUtility.WorldToScreenPoint(null, rect.position) + " screenSize=" + Screen.width + "x" + Screen.height);
        }

        private void SetVisible(bool show)
        {
            if (show && (uiHolder == null || nativeWindow == null))
            {
                try { CreateNativeUI(); }
                catch (Exception ex)
                {
                    if (uiHolder != null) Destroy(uiHolder);
                    uiHolder = null;
                    nativeWindow = null;
                    inputs = null;
                    visible = false;
                    Debug.LogException(ex);
                    return;
                }
            }
            if (!show) BlurInputs();
            visible = show;
            if (uiHolder != null) uiHolder.SetActive(show);
            if (show)
            {
                uiHolder.transform.SetAsLastSibling();
                // Recenter on opening so a resolution change never strands the panel off-screen.
                nativeWindow.Position = Vector2.zero;
                FitWindow();
            }
        }

        private void CreateNativeUI()
        {
            // Use the game's actual prefabs: the same borders, blur, fonts and button states.
            uiHolder = NativeUI.Builder.CreateHolder(NativeUI.Builder.SceneToAttach.CurrentScene, "Local Part Editor UI");
            if (uiHolder.transform.parent == null) throw new InvalidOperationException("Build UI canvas is not ready.");
            nativeWindow = NativeUI.Builder.CreateWindow(uiHolder.transform, NativeUI.Builder.GetRandomID(),
                500, 650, 0, 0, true, false, 1f, "Part Editor  [F6]");
            nativeWindow.CreateLayoutGroup(NativeUI.Type.Vertical, TextAnchor.UpperCenter, 8,
                new RectOffset(20, 20, 16, 16));
            Transform content = nativeWindow.ChildrenHolder;
            partLabel = Label(content, 452, 36, "Selected part", 25);
            NativeUI.Container navigation = Row(content, 32);
            previousButton = NativeUI.Builder.CreateButton(navigation, 44, 32, onClick: delegate { Cycle(-1); }, text: "<");
            countLabel = Label(navigation, 332, 32, "No selected part", 20);
            nextButton = NativeUI.Builder.CreateButton(navigation, 44, 32, onClick: delegate { Cycle(1); }, text: ">");
            Label(content, 452, 28, "Scale: 1 = original size / negative = flip", 18);

            inputs = new NativeUI.TextInput[5];
            string[] labels = { "Position X", "Position Y", "Width scale", "Height scale", "Angle (degrees)" };
            for (int i = 0; i < inputs.Length; i++)
            {
                int index = i;
                NativeUI.Container row = Row(content, 44);
                NativeUI.Label label = Label(row, 210, 44, labels[i], 22);
                label.TextAlignment = TMPro.TextAlignmentOptions.MidlineLeft;
                inputs[i] = NativeUI.Builder.CreateTextInput(row, 226, 44, text: "", onChange: delegate(string value)
                {
                    if (!creatingUI) fields[index] = value;
                });
                inputs[i].field.characterLimit = 32;
                inputs[i].field.textComponent.fontSize = 22;
            }
            NativeUI.Container actions = Row(content, 42);
            NativeUI.Builder.CreateButton(actions, 218, 42, onClick: Apply, text: "Apply");
            NativeUI.Builder.CreateButton(actions, 218, 42, onClick: delegate { BlurInputs(); RefreshFields(); }, text: "Reload values");
            NativeUI.Container history = Row(content, 42);
            NativeUI.Builder.CreateButton(history, 101, 42, onClick: delegate { History(false); }, text: "Undo");
            NativeUI.Builder.CreateButton(history, 101, 42, onClick: delegate { History(true); }, text: "Redo");
            NativeUI.Builder.CreateButton(history, 218, 42, onClick: delegate { closePending = true; }, text: "Close");
            statusLabel = Label(content, 452, 60, "", 18);
            RefreshFields();
        }

        private static NativeUI.Container Row(Transform parent, int height)
        {
            NativeUI.Container row = NativeUI.Builder.CreateContainer(parent, 452, height);
            row.CreateLayoutGroup(NativeUI.Type.Horizontal, TextAnchor.MiddleCenter, 16);
            return row;
        }

        private static NativeUI.Label Label(Transform parent, int width, int height, string text, int size)
        {
            NativeUI.Label label = NativeUI.Builder.CreateLabel(parent, width, height, text: text);
            label.FontSize = size;
            label.AutoFontResize = false;
            label.TextAlignment = TMPro.TextAlignmentOptions.Center;
            return label;
        }

        private void FitWindow()
        {
            Canvas canvas = nativeWindow.rectTransform.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            float canvasScale = Mathf.Max(0.01f, canvas.scaleFactor);
            float scale = Mathf.Min(1f, Mathf.Min((Screen.width - 32) / (500f * canvasScale),
                (Screen.height - 48) / (650f * canvasScale)));
            nativeWindow.rectTransform.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        }

        private void BlurInputs()
        {
            if (inputs == null || uiHolder == null) return;
            foreach (NativeUI.TextInput input in inputs)
                if (input != null && input.field != null) input.field.DeactivateInputField();
        }

        private void SyncLabels()
        {
            if (uiHolder == null || nativeWindow == null) return;
            partLabel.Text = target != null ? target.name.Replace("(Clone)", "") : "No selected part";
            countLabel.Text = target != null ? "Part " + (Array.IndexOf(selection, target) + 1) + " of " + selection.Length : "Select a part in the builder";
            previousButton.Active = nextButton.Active = selection.Length > 1;
            statusLabel.Text = status;
            statusLabel.Color = failed ? new Color(1f, 0.55f, 0.45f) : Color.white;
        }

        private void RefreshFields()
        {
            failed = false;
            if (target == null)
            {
                status = "Select a placed part, then open the editor (F6).";
                fields = new string[5];
            }
            else
            {
                Orientation orientation = target.orientation.orientation.Value;
                fields = new[] { EditorValues.Format(target.Position.x), EditorValues.Format(target.Position.y),
                    EditorValues.Format(orientation.x), EditorValues.Format(orientation.y), EditorValues.Format(orientation.z) };
                status = "Edit values, then click Apply. 1 = original scale.";
            }
            if (inputs != null && uiHolder != null)
            {
                creatingUI = true;
                for (int i = 0; i < inputs.Length; i++)
                {
                    inputs[i].Text = fields[i] ?? "";
                    inputs[i].field.interactable = target != null;
                }
                creatingUI = false;
            }
            SyncLabels();
        }

        private void Cycle(int delta)
        {
            if (selection.Length == 0) return;
            int index = Array.IndexOf(selection, target);
            target = selection[(index + delta + selection.Length) % selection.Length];
            BlurInputs();
            RefreshFields();
        }

        private void Apply()
        {
            // Read the TMP fields directly, including text whose edit event has not fired yet.
            if (inputs != null && uiHolder != null)
                for (int i = 0; i < inputs.Length; i++) fields[i] = inputs[i].Text;
            float[] values;
            string error;
            if (!EditorValues.Validate(fields, out values, out error)) { status = error; failed = true; return; }
            BuildManager manager = BuildManager.main;
            if (target == null || manager == null || !manager.buildGrid.GetSelectedParts().Contains(target))
            { status = "Selection changed. Select the part again."; failed = true; return; }
            if (Undo.main == null) { status = "Undo is not ready. Try again in the build screen."; failed = true; return; }
            Part part = target;
            Vector2 oldPosition = part.Position;
            Orientation oldOrientation = part.orientation.orientation.Value.GetCopy();
            try
            {
                Undo.main.RecordStatChangeStep(new[] { part }, delegate
                {
                    part.Position = new Vector2(values[0], values[1]);
                    part.orientation.orientation.Value = new Orientation(values[2], values[3], values[4]);
                    part.orientation.ApplyOrientation();
                }, true);
                if (BuildState.main != null) BuildState.main.UpdatePersistent_NoCache();
                BlurInputs();
                RefreshFields();
                status = "Applied to this part. Use Undo to revert.";
            }
            catch (Exception ex)
            {
                part.Position = oldPosition;
                part.orientation.orientation.Value = oldOrientation;
                part.orientation.ApplyOrientation();
                failed = true;
                status = "Could not apply. Details are in Player.log.";
                Debug.LogException(ex);
            }
        }

        private void History(bool redo)
        {
            if (Undo.main == null) return;
            try
            {
                BlurInputs();
                if (redo) Undo.main.RedoStep(); else Undo.main.UndoStep();
                if (BuildState.main != null) BuildState.main.UpdatePersistent_NoCache();
                target = null; // Native undo can destroy/recreate Part instances.
                selection = new Part[0];
                RefreshFields();
                status = "History updated. Select a part to continue.";
                failed = false;
            }
            catch (Exception ex) { failed = true; status = "Undo/redo failed. See Player.log."; Debug.LogException(ex); }
        }
    }
}
