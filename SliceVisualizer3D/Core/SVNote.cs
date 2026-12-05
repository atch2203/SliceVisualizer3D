using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SliceVisualizer3D.Core;

/// <summary>
/// A display-only copy of the game's note cube. Caches its color controllers once,
/// so recoloring a pooled note doesn't search its children again.
/// </summary>
internal class SVNote : MonoBehaviour
{
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    // The arrow keeps the prefab's own (white) color
    private static readonly string[] UncoloredParts = ["NoteArrow", "NoteArrowGlow"];
    // The copied cube carries both symbols; like the game's ColorNoteVisuals, show only the one that applies
    private static readonly string[] ArrowParts = ["NoteArrow", "NoteArrowGlow"];
    private static readonly string[] DotParts = ["NoteCircleGlow"];

    // Pushes the slice outline just outside the cube's faces, so the faces don't hide it
    private const float OutlineInflate = 1.02f;

    // Cube corners are indexed by bits: bit 0 = +x, bit 1 = +y, bit 2 = +z.
    // An edge joins two corners that differ in exactly one bit.
    private static readonly (int A, int B)[] CubeEdges =
        Enumerable.Range(0, 8)
            .SelectMany(corner => new[] { 1, 2, 4 }
                .Where(bit => (corner & bit) == 0)
                .Select(bit => (corner, corner | bit)))
            .ToArray();

    private MaterialPropertyBlockController[] _colorControllers = [];
    private MeshRenderer[] _arrowRenderers = [];
    private MeshRenderer[] _dotRenderers = [];
    // The game's dissolve effect on the cube and arrow: cutout 0 = solid, 1 = gone
    private CutoutEffect[] _cutoutEffects = [];
    private Transform _cutPlane = null!;
    private MeshRenderer _cutPlaneRenderer = null!;
    // Per-note override of the shared plane material's color, so each plane fades on its own
    private MaterialPropertyBlock _cutPlaneBlock = null!;
    // The shared plane material's color: its alpha is the plane's opacity when fully visible
    private Color _cutPlaneColor;
    // This note's cut color (plane and lines); the plane keeps _cutPlaneColor's alpha
    private Color _cutColor;
    // Outline line width, in world units
    private float _lineWidth;
    private LineRenderer _planeBorder = null!;
    private LineRenderer _sliceOutline = null!;
    private readonly Vector3[] _cubeCorners = new Vector3[8];
    // The cube's center, in this note's local space
    private Vector3 _cubeCenter;
    // Reused every cut to avoid allocating
    private readonly List<Vector3> _crossings = new List<Vector3>(6);

    /// <summary>
    /// Song time (seconds, stops while paused) when this note was last handed out by the pool
    /// </summary>
    internal float SpawnTime { get; set; }

    /// <summary>
    /// The display grid slot (lane, layer) this note occupies
    /// </summary>
    internal (int Lane, int Layer) Slot { get; set; }

    /// <summary>
    /// Call once, right after adding this component to a fresh copy of the note cube.
    /// Both materials are shared by every note and already carry their colors.
    /// Sizes and timing come from config, read once here: changes apply to notes created later (the next map).
    /// </summary>
    internal void Init(Material cutPlaneMaterial, Material lineMaterial, PluginConfig config)
    {
        _lineWidth = config.LineWidth;
        _colorControllers = GetComponentsInChildren<MaterialPropertyBlockController>(includeInactive: true)
            .Where(controller => !UncoloredParts.Contains(controller.name))
            .ToArray();
        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(includeInactive: true);
        _arrowRenderers = renderers.Where(meshRenderer => ArrowParts.Contains(meshRenderer.name)).ToArray();
        _dotRenderers = renderers.Where(meshRenderer => DotParts.Contains(meshRenderer.name)).ToArray();
        _cutoutEffects = GetComponentsInChildren<CutoutEffect>(includeInactive: true);
        if (_cutoutEffects.Length == 0)
        {
            Plugin.Log.Warn("No CutoutEffect on the note copy; display notes won't dissolve");
        }
        _cutPlaneColor = cutPlaneMaterial.GetColor(ColorId);
        _cutColor = _cutPlaneColor;
        _cutPlaneBlock = new MaterialPropertyBlock();

        Bounds cubeBounds = GetComponent<MeshFilter>().sharedMesh.bounds;
        _cubeCenter = cubeBounds.center;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 offset = new Vector3(
                (corner & 1) == 0 ? -1 : 1,
                (corner & 2) == 0 ? -1 : 1,
                (corner & 4) == 0 ? -1 : 1);
            _cubeCorners[corner] = cubeBounds.center + Vector3.Scale(offset, cubeBounds.extents) * OutlineInflate;
        }

        _cutPlane = CreateCutPlane(cutPlaneMaterial, cubeBounds.size, config.CutPlaneOverhang, config.CutPlaneThickness);
        _cutPlaneRenderer = _cutPlane.GetComponent<MeshRenderer>();
        _planeBorder = CreateLoopLine("CutPlaneBorder", lineMaterial);
        _sliceOutline = CreateLoopLine("SliceOutline", lineMaterial);
    }

    /// <summary>
    /// A thin box through the cube's center. overhang and thickness are relative to the cube's size.
    /// </summary>
    private Transform CreateCutPlane(Material material, Vector3 cubeSize, float overhang, float thickness)
    {
        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plane.name = "CutPlane";
        // Primitives come with a collider; the display must not interact with sabers
        Destroy(plane.GetComponent<Collider>());

        plane.transform.SetParent(transform, worldPositionStays: false);
        plane.transform.localScale = new Vector3(
            cubeSize.x * overhang,
            cubeSize.y * overhang,
            cubeSize.z * thickness);

        plane.GetComponent<MeshRenderer>().sharedMaterial = material;

        return plane.transform;
    }

    /// <summary>
    /// A closed line drawn in this note's local space
    /// </summary>
    private LineRenderer CreateLoopLine(string lineName, Material material)
    {
        var lineObject = new GameObject(lineName);
        lineObject.transform.SetParent(transform, worldPositionStays: false);

        var line = lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = _lineWidth;
        line.sharedMaterial = material;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    /// <summary>
    /// Shows the cut, given in this cube's local space: the plane passes through point,
    /// faces along normal, and its up edge follows the saber's swing
    /// </summary>
    internal void SetCut(Vector3 point, Vector3 normal, Vector3 saberDirection)
    {
        Quaternion planeRotation = Quaternion.LookRotation(normal, saberDirection);
        // Center the square over the slice, not wherever the saber happened to cross
        // The point on the cut plane closest to the cube's center: step back along the normal by its signed distance
        Vector3 unitNormal = normal.normalized;
        Vector3 planeCenter = _cubeCenter - unitNormal * Vector3.Dot(_cubeCenter - point, unitNormal);
        _cutPlane.localPosition = planeCenter;
        _cutPlane.localRotation = planeRotation;
        _cutPlane.gameObject.SetActive(true);

        // Border: the plane's four corners, in order around its edge
        Vector3 half = _cutPlane.localScale * 0.5f;
        _planeBorder.positionCount = 4;
        _planeBorder.SetPosition(0, planeCenter + planeRotation * new Vector3(-half.x, -half.y, 0f));
        _planeBorder.SetPosition(1, planeCenter + planeRotation * new Vector3(half.x, -half.y, 0f));
        _planeBorder.SetPosition(2, planeCenter + planeRotation * new Vector3(half.x, half.y, 0f));
        _planeBorder.SetPosition(3, planeCenter + planeRotation * new Vector3(-half.x, half.y, 0f));
        _planeBorder.gameObject.SetActive(true);

        // Slice outline: where the plane meets the cube's surface
        _crossings.Clear();
        FindCubeCrossings(point, normal, _crossings);
        bool hasSlice = _crossings.Count >= 3;
        if (hasSlice)
        {
            SortAroundAxis(_crossings, normal);
            _sliceOutline.positionCount = _crossings.Count;
            for (int i = 0; i < _crossings.Count; i++)
            {
                _sliceOutline.SetPosition(i, _crossings[i]);
            }
        }
        _sliceOutline.gameObject.SetActive(hasSlice);
    }

    /// <summary>
    /// Adds to crossings every point where the plane (through point, facing normal) crosses one of
    /// the cube's edges. A flat cut through a box crosses 3 to 6 of its 12 edges.
    /// </summary>
    private void FindCubeCrossings(Vector3 point, Vector3 normal, List<Vector3> crossings)
    {
        foreach(var (a, b) in CubeEdges)
        {
            Vector3 av = _cubeCorners[a], bv = _cubeCorners[b];
            float adist = Vector3.Dot(av-point, normal);
            float bdist = Vector3.Dot(bv-point, normal);
            if (adist * bdist < 0)
            {
                Vector3 crossing = Vector3.Lerp(av, bv, Mathf.Abs(adist) / (Mathf.Abs(adist) + Mathf.Abs(bdist)));
                crossings.Add(crossing);
            }
        }
    }

    /// <summary>
    /// Orders points by their angle around axis, so connecting them in order traces a polygon's edge
    /// </summary>
    private static void SortAroundAxis(List<Vector3> points, Vector3 axis)
    {
        Vector3 center = Vector3.zero;
        foreach (Vector3 p in points)
        {
            center += p;
        }
        center /= points.Count;

        // Any two directions perpendicular to the axis, and to each other
        Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 v = Vector3.Cross(axis, u);
        points.Sort((a, b) =>
            Mathf.Atan2(Vector3.Dot(a - center, v), Vector3.Dot(a - center, u))
                .CompareTo(Mathf.Atan2(Vector3.Dot(b - center, v), Vector3.Dot(b - center, u))));
    }

    /// <summary>
    /// Animates the note for progress through its lifetime (0 = just cut, 1 = despawning).
    /// The controller calls this every frame, from the same clock that decides when to despawn.
    /// </summary>
    internal void SetProgress(float progress)
    {
        SetVisibility(VisibilityAt(Mathf.Clamp01(progress)));
    }

    /// <summary>
    /// How visible the note is (1 = fully, 0 = gone) at progress through its lifetime (0 = just cut, 1 = despawning)
    /// </summary>
    private static float VisibilityAt(float progress)
    {
        float opacity = 1 - Mathf.Pow(progress, 2);
        return opacity;
    }

    /// <summary>
    /// Applies one visibility (1 = fully shown, 0 = gone) to every part of the display
    /// </summary>
    internal void SetVisibility(float visibility)
    {
        foreach (CutoutEffect cutout in _cutoutEffects)
        {
            cutout.SetCutout(1f - visibility);
        }

        Color planeColor = _cutColor;
        planeColor.a = _cutPlaneColor.a * visibility;
        _cutPlaneBlock.SetColor(ColorId, planeColor);
        _cutPlaneRenderer.SetPropertyBlock(_cutPlaneBlock);

        // The line shader draws opaque, so thin the lines out instead of fading them
        _planeBorder.widthMultiplier = _lineWidth * visibility;
        _sliceOutline.widthMultiplier = _lineWidth * visibility;
    }

    /// <summary>
    /// Colors this note's cut plane and outlines (the plane keeps its own opacity)
    /// </summary>
    internal void SetCutColor(Color color)
    {
        _cutColor = color;
        _planeBorder.startColor = _planeBorder.endColor = color;
        _sliceOutline.startColor = _sliceOutline.endColor = color;
    }

    internal void HideCut()
    {
        _cutPlane.gameObject.SetActive(false);
        _planeBorder.gameObject.SetActive(false);
        _sliceOutline.gameObject.SetActive(false);
    }

    /// <summary>
    /// Shows the arrow for a directional note, or the dot for an any-direction note
    /// </summary>
    internal void SetDirectional(bool directional)
    {
        foreach (MeshRenderer arrow in _arrowRenderers)
        {
            arrow.enabled = directional;
        }
        foreach (MeshRenderer dot in _dotRenderers)
        {
            dot.enabled = !directional;
        }
    }

    internal void SetColor(Color color)
    {
        foreach (var controller in _colorControllers)
        {
            controller.materialPropertyBlock.SetColor(ColorId, color);
            controller.ApplyChanges();
        }
    }

    internal void Place(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, rotation);
    }
}
