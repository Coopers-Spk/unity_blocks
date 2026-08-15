using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Per-layer grid painter for authoring patterns (spec D6, D10).
///
/// Click-time behaviour follows D8: physically impossible placements (overlap, out of
/// bounds) are refused outright, while recoverable ones (an unsupported brick, a step
/// ordered before its support) are allowed and surfaced as warnings — otherwise you could
/// never place a roof before its pillar.
///
/// Every mutation goes through Undo.RecordObject and marks the asset dirty (D18), and
/// validation is cached and invalidated on edit rather than recomputed per repaint (D19),
/// because IMGUI repaints continuously.
/// </summary>
public class PatternEditorWindow : EditorWindow
{
    const float k_MinCellPixels = 18f;
    const float k_MaxCellPixels = 46f;
    const float k_SidebarWidth = 190f;

    PatternAsset m_Pattern;
    ColourPalette m_Palette;
    BrickDefinition[] m_Shapes = new BrickDefinition[0];

    int m_ShapeIndex;
    BrickColour m_Colour = BrickColour.Red;
    Rot90 m_Rotation = Rot90.Deg0;
    int m_Layer;
    bool m_ShowLayerBelow = true;

    // Serialized so the preference survives domain reloads and window docking.
    [SerializeField] bool m_LivePreview = true;

    Vector2 m_StepScroll;

    // Cached validation (D19). Never recompute on the repaint path.
    ValidationResult m_Authoring;
    ValidationResult m_Runtime;
    bool m_ValidationDirty = true;

    BrickDefinition CurrentShape
        => m_Shapes.Length > 0 ? m_Shapes[Mathf.Clamp(m_ShapeIndex, 0, m_Shapes.Length - 1)] : null;

    [MenuItem("DuploMR/Pattern Editor")]
    public static void Open() => Open(null);

    /// <summary>Opens the window, optionally focused on a specific pattern.</summary>
    public static void Open(PatternAsset pattern)
    {
        var window = GetWindow<PatternEditorWindow>("Duplo Pattern");
        window.minSize = new Vector2(560f, 420f);

        if (pattern != null)
        {
            window.m_Pattern = pattern;
            window.m_Layer = 0;
            window.m_ValidationDirty = true;
        }

        window.Focus();
    }

    void OnEnable()
    {
        ReloadAssets();
        if (m_Pattern == null) m_Pattern = GuessPattern();
        m_ValidationDirty = true;
        Undo.undoRedoPerformed += OnUndoRedo;
    }

    /// <summary>
    /// Prefer whatever is selected in the Project window, else the only pattern that
    /// exists. Saves the near-universal first action of hunting for the asset.
    /// </summary>
    static PatternAsset GuessPattern()
    {
        if (Selection.activeObject is PatternAsset selected) return selected;

        var guids = AssetDatabase.FindAssets("t:PatternAsset");
        return guids.Length == 1
            ? AssetDatabase.LoadAssetAtPath<PatternAsset>(AssetDatabase.GUIDToAssetPath(guids[0]))
            : null;
    }

    void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

    void OnUndoRedo()
    {
        m_ValidationDirty = true;

        // Without this the 3D preview silently desyncs from the asset after a Ctrl+Z,
        // which is worse than having no preview at all.
        SyncPreview();

        Repaint();
    }

    void ReloadAssets()
    {
        var shapes = new List<BrickDefinition>();
        foreach (var guid in AssetDatabase.FindAssets("t:BrickDefinition"))
        {
            var shape = AssetDatabase.LoadAssetAtPath<BrickDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (shape != null) shapes.Add(shape);
        }

        shapes.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        m_Shapes = shapes.ToArray();

        if (m_Palette != null) return;

        var paletteGuids = AssetDatabase.FindAssets("t:ColourPalette");
        if (paletteGuids.Length > 0)
            m_Palette = AssetDatabase.LoadAssetAtPath<ColourPalette>(
                AssetDatabase.GUIDToAssetPath(paletteGuids[0]));
    }

    // ---- layout ---------------------------------------------------------------

    void OnGUI()
    {
        DrawHeader();

        if (m_Pattern == null)
        {
            EditorGUILayout.HelpBox("Assign a PatternAsset to begin, or create one via " +
                                    "Assets > Create > DuploMR > Pattern.", MessageType.Info);
            return;
        }

        if (m_Shapes.Length == 0)
        {
            EditorGUILayout.HelpBox("No BrickDefinition assets found. Run " +
                                    "'DuploMR/Create Seed Assets'.", MessageType.Warning);
            return;
        }

        RefreshValidationIfDirty();

        using (new EditorGUILayout.HorizontalScope())
        {
            DrawSidebar();
            DrawGrid();
        }

        DrawIssues();
    }

    void DrawHeader()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            var pattern = (PatternAsset)EditorGUILayout.ObjectField(
                m_Pattern, typeof(PatternAsset), false, GUILayout.Width(220));

            if (pattern != m_Pattern)
            {
                m_Pattern = pattern;
                m_Layer = 0;
                m_ValidationDirty = true;
            }

            m_Palette = (ColourPalette)EditorGUILayout.ObjectField(
                m_Palette, typeof(ColourPalette), false, GUILayout.Width(160));

            GUILayout.FlexibleSpace();

            if (m_Pattern != null)
                GUILayout.Label($"{m_Pattern.StepCount} step(s) · {m_Pattern.Status}",
                                EditorStyles.miniLabel);

            if (GUILayout.Button("Reload Shapes", EditorStyles.toolbarButton))
                ReloadAssets();
        }
    }

    void DrawSidebar()
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(k_SidebarWidth)))
        {
            EditorGUILayout.LabelField("Layer", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("◀", GUILayout.Width(28))) m_Layer = Mathf.Max(0, m_Layer - 1);
                GUILayout.Label(m_Layer.ToString(), EditorStyles.centeredGreyMiniLabel,
                                GUILayout.Width(40));
                if (GUILayout.Button("▶", GUILayout.Width(28))) m_Layer++;
            }

            m_ShowLayerBelow = EditorGUILayout.ToggleLeft("Ghost layer below", m_ShowLayerBelow);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Shape", EditorStyles.boldLabel);
            for (var i = 0; i < m_Shapes.Length; i++)
            {
                var selected = i == m_ShapeIndex;
                if (GUILayout.Toggle(selected, m_Shapes[i].ShapeLabel, EditorStyles.miniButton) && !selected)
                    m_ShapeIndex = i;
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Colour", EditorStyles.boldLabel);
            foreach (BrickColour colour in System.Enum.GetValues(typeof(BrickColour)))
                DrawColourRow(colour);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Rotation", EditorStyles.boldLabel);
            m_Rotation = (Rot90)EditorGUILayout.EnumPopup(m_Rotation);
            EditorGUILayout.LabelField("Press R to rotate", EditorStyles.miniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("click place · alt/right erase", EditorStyles.miniLabel);

            EditorGUILayout.Space();
            DrawPreviewControls();

            EditorGUILayout.Space();
            DrawStepList();
        }
    }

    void DrawColourRow(BrickColour colour)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            var swatch = GUILayoutUtility.GetRect(16, 16, GUILayout.Width(16), GUILayout.Height(16));
            EditorGUI.DrawRect(swatch, ColourOf(colour));

            var selected = m_Colour == colour;
            var label = m_Palette != null ? m_Palette.DisplayNameOf(colour) : colour.ToString();

            if (GUILayout.Toggle(selected, label, EditorStyles.miniButton) && !selected)
                m_Colour = colour;
        }
    }

    void DrawPreviewControls()
    {
        EditorGUILayout.LabelField("3D Preview", EditorStyles.boldLabel);

        m_LivePreview = EditorGUILayout.ToggleLeft("Live rebuild", m_LivePreview);

        var preview = FindPreview();

        if (preview != null)
        {
            EditorGUILayout.LabelField($"linked: {preview.name}", EditorStyles.miniLabel);

            if (GUILayout.Button("Rebuild Now", EditorStyles.miniButton))
                SyncPreview(force: true);

            if (GUILayout.Button("Frame in Scene", EditorStyles.miniButton))
            {
                Selection.activeGameObject = preview.gameObject;
                SceneView.FrameLastActiveSceneView();
            }

            return;
        }

        EditorGUILayout.LabelField("no preview in open scene", EditorStyles.miniLabel);

        if (!GUILayout.Button("Open Preview Scene", EditorStyles.miniButton)) return;

        const string scenePath = "Assets/_Project/Scenes/PatternPreview.unity";

        if (System.IO.File.Exists(scenePath))
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                SyncPreview(force: true);
            }
        }
        else
        {
            Debug.LogWarning("[DuploMR] No preview scene yet. Run 'DuploMR/Create Preview Scene'.");
        }
    }

    /// <summary>
    /// Finds a PatternPreview in any loaded scene. Prefers one already pointed at the
    /// pattern being edited, so several previews can coexist without fighting.
    /// </summary>
    PatternPreview FindPreview()
    {
        var previews = Object.FindObjectsByType<PatternPreview>(FindObjectsSortMode.None);
        if (previews.Length == 0) return null;

        foreach (var preview in previews)
            if (preview.Pattern == m_Pattern) return preview;

        return previews[0];
    }

    /// <summary>
    /// Rebuilds the linked 3D preview. Called after every mutation so painting in 2D
    /// updates the model beside it — the whole point of the birds-eye view is that the
    /// 3D result is visible at the same time.
    /// </summary>
    void SyncPreview(bool force = false)
    {
        if (!m_LivePreview && !force) return;
        if (m_Pattern == null) return;

        var preview = FindPreview();
        if (preview == null) return;

        // Repoint the preview if it was showing a different pattern. This IS a persistent
        // change to the component, so it gets dirtied; the generated geometry below is
        // regenerable and deliberately is not.
        if (preview.Pattern != m_Pattern)
        {
            preview.Configure(m_Pattern, preview.Palette);
            EditorUtility.SetDirty(preview);
        }

        preview.Rebuild();
    }

    void DrawStepList()
    {
        EditorGUILayout.LabelField("Steps", EditorStyles.boldLabel);

        using (var scroll = new EditorGUILayout.ScrollViewScope(m_StepScroll, GUILayout.Height(150)))
        {
            m_StepScroll = scroll.scrollPosition;

            for (var i = 0; i < m_Pattern.StepCount; i++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var step = m_Pattern.Steps[i];
                    var onThisLayer = step.HasDefinition && OccupiesLayer(step, m_Layer);

                    var style = onThisLayer ? EditorStyles.miniBoldLabel : EditorStyles.miniLabel;
                    GUILayout.Label($"{i:D2} {step}", style);

                    GUILayout.FlexibleSpace();

                    using (new EditorGUI.DisabledScope(i == 0))
                        if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(20)))
                            MoveStep(i, i - 1);

                    using (new EditorGUI.DisabledScope(i == m_Pattern.StepCount - 1))
                        if (GUILayout.Button("▼", EditorStyles.miniButtonMid, GUILayout.Width(20)))
                            MoveStep(i, i + 1);

                    if (GUILayout.Button("✕", EditorStyles.miniButtonRight, GUILayout.Width(20)))
                    {
                        RemoveStep(i);
                        break;
                    }
                }
            }
        }
    }

    void DrawGrid()
    {
        var width = m_Pattern.BaseplateWidthStuds;
        var depth = m_Pattern.BaseplateDepthStuds;

        var area = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(true),
                                            GUILayout.ExpandHeight(true));

        var cell = Mathf.Clamp(Mathf.Floor(Mathf.Min((area.width - 20f) / width,
                                                     (area.height - 20f) / depth)),
                               k_MinCellPixels, k_MaxCellPixels);

        var grid = new Rect(area.x + 10f, area.y + 10f, width * cell, depth * cell);

        EditorGUI.DrawRect(grid, new Color(0.16f, 0.30f, 0.16f));
        DrawGridLines(grid, cell, width, depth);

        if (m_ShowLayerBelow && m_Layer > 0)
            DrawBricksOnLayer(m_Layer - 1, grid, cell, depth, 0.28f);

        DrawBricksOnLayer(m_Layer, grid, cell, depth, 1f);

        HandleGridInput(grid, cell, width, depth);
    }

    static void DrawGridLines(Rect grid, float cell, int width, int depth)
    {
        var line = new Color(1f, 1f, 1f, 0.10f);

        for (var x = 0; x <= width; x++)
            EditorGUI.DrawRect(new Rect(grid.x + x * cell, grid.y, 1f, grid.height), line);

        for (var z = 0; z <= depth; z++)
            EditorGUI.DrawRect(new Rect(grid.x, grid.y + z * cell, grid.width, 1f), line);
    }

    void DrawBricksOnLayer(int layer, Rect grid, float cell, int depth, float alpha)
    {
        for (var i = 0; i < m_Pattern.StepCount; i++)
        {
            var step = m_Pattern.Steps[i];
            if (!step.HasDefinition || !OccupiesLayer(step, layer)) continue;

            var cells = PatternGeometry.OccupiedCells(step);
            var rect = RectFor(cells, grid, cell, depth);

            var colour = ColourOf(step.Colour);
            colour.a = alpha;
            EditorGUI.DrawRect(rect, colour);

            // Border, so adjacent bricks of the same colour stay distinguishable.
            var border = new Color(0f, 0f, 0f, alpha * 0.55f);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), border);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), border);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), border);
            EditorGUI.DrawRect(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), border);

            if (alpha > 0.9f && cell >= 24f)
                GUI.Label(rect, $" {i}", EditorStyles.miniLabel);
        }
    }

    void HandleGridInput(Rect grid, float cell, int width, int depth)
    {
        var e = Event.current;

        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.R)
        {
            m_Rotation = (Rot90)(((int)m_Rotation + 1) % 4);
            e.Use();
            Repaint();
            return;
        }

        if (e.type != EventType.MouseDown || !grid.Contains(e.mousePosition)) return;

        var cellPos = CellAt(e.mousePosition, grid, cell, depth);
        if (cellPos.x < 0 || cellPos.y < 0 || cellPos.x >= width || cellPos.y >= depth) return;

        if (e.alt || e.button == 1) EraseAt(cellPos);
        else PlaceAt(cellPos);

        e.Use();
        Repaint();
    }

    // ---- mutations ------------------------------------------------------------

    void PlaceAt(Vector2Int cellPos)
    {
        var shape = CurrentShape;
        if (shape == null) return;

        var candidate = new BrickPlacement(shape, cellPos.x, cellPos.y, m_Layer, m_Rotation, m_Colour);

        // D8: refuse the impossible tier only. Unsupported bricks are permitted.
        if (!PatternValidator.CanPlace(m_Pattern, candidate, out var issue))
        {
            ShowNotification(new GUIContent(issue.Message));
            return;
        }

        Undo.RecordObject(m_Pattern, "Place Brick");

        var steps = new List<BrickPlacement>(m_Pattern.Steps) { candidate };
        m_Pattern.SetSteps(steps);

        AfterEdit();
    }

    void EraseAt(Vector2Int cellPos)
    {
        for (var i = m_Pattern.StepCount - 1; i >= 0; i--)
        {
            var step = m_Pattern.Steps[i];
            if (!step.HasDefinition || !OccupiesLayer(step, m_Layer)) continue;

            var cells = PatternGeometry.OccupiedCells(step);
            if (!cells.Contains(cellPos)) continue;

            RemoveStep(i);
            return;
        }
    }

    void RemoveStep(int index)
    {
        Undo.RecordObject(m_Pattern, "Remove Brick");

        var steps = new List<BrickPlacement>(m_Pattern.Steps);
        steps.RemoveAt(index);
        m_Pattern.SetSteps(steps);

        AfterEdit();
    }

    void MoveStep(int from, int to)
    {
        Undo.RecordObject(m_Pattern, "Reorder Step");

        var steps = new List<BrickPlacement>(m_Pattern.Steps);
        var moved = steps[from];
        steps.RemoveAt(from);
        steps.Insert(to, moved);
        m_Pattern.SetSteps(steps);

        AfterEdit();
    }

    void AfterEdit()
    {
        EditorUtility.SetDirty(m_Pattern);
        m_ValidationDirty = true;

        // D17: an edit that breaks Runtime validity must not leave the Ready flag lying.
        PatternStatusGate.DemoteIfInvalid(m_Pattern, out _);

        SyncPreview();
    }

    // ---- validation -----------------------------------------------------------

    void RefreshValidationIfDirty()
    {
        if (!m_ValidationDirty) return;

        m_Authoring = PatternValidator.Validate(m_Pattern, ValidationLevel.Authoring);
        m_Runtime = PatternValidator.Validate(m_Pattern, ValidationLevel.Runtime);
        m_ValidationDirty = false;
    }

    void DrawIssues()
    {
        if (m_Authoring == null) return;

        if (m_Runtime.IsValid && !m_Runtime.HasWarnings)
        {
            EditorGUILayout.HelpBox("Valid — this pattern can be built as ordered.", MessageType.Info);
            return;
        }

        var type = m_Authoring.IsValid ? MessageType.Warning : MessageType.Error;
        EditorGUILayout.HelpBox(
            $"{m_Authoring.ErrorCount} error(s), {m_Runtime.Issues.Count - m_Authoring.ErrorCount} " +
            "issue(s) blocking promotion to Ready.", type);

        foreach (var issue in m_Runtime.Issues)
            EditorGUILayout.LabelField(issue.ToString(), EditorStyles.miniLabel);
    }

    // ---- helpers --------------------------------------------------------------

    static bool OccupiesLayer(in BrickPlacement placement, int layer)
        => layer >= placement.Layer && layer < PatternGeometry.TopLayer(placement);

    Color ColourOf(BrickColour colour)
        => m_Palette != null ? m_Palette.DisplayColourOf(colour) : Color.magenta;

    /// <summary>
    /// Screen rect for a footprint. Z is flipped: the data model has +Z running away from
    /// the origin corner, while IMGUI's Y grows downward. Without this flip the painter
    /// would show every pattern mirrored against the preview.
    /// </summary>
    static Rect RectFor(RectInt cells, Rect grid, float cell, int depthStuds)
        => new Rect(grid.x + cells.xMin * cell,
                    grid.y + (depthStuds - cells.yMax) * cell,
                    cells.width * cell,
                    cells.height * cell);

    /// <summary>Inverse of <see cref="RectFor"/> for a single cell.</summary>
    static Vector2Int CellAt(Vector2 mouse, Rect grid, float cell, int depthStuds)
        => new Vector2Int(Mathf.FloorToInt((mouse.x - grid.x) / cell),
                          depthStuds - 1 - Mathf.FloorToInt((mouse.y - grid.y) / cell));
}
