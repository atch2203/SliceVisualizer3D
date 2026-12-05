using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Pool;
using Zenject;

namespace SliceVisualizer3D.Core;

internal class SVGameController : IInitializable, ITickable, IDisposable
{
    [Inject]
    private readonly ColorManager _colorManager = null!;
    [Inject]
    private readonly BeatmapObjectManager _beatmapObjectManager = null!;
    [Inject(Id = "SVNotePrefab")]
    private readonly GameNoteController _gameNoteController = null!;
    [InjectOptional(Id = "SVObstaclePrefab")]
    private readonly ObstacleController? _obstaclePrefab = null;
    [Inject]
    private readonly PluginConfig _config = null!;
    // The song's clock: stops while the game is paused
    [Inject]
    private readonly IAudioTimeSource _audioTimeSource = null!;

    private const float DefaultColorAlpha = 1f;
    // The middle of the standard 4 lanes x 3 layers grid, in lane/layer units, so the config's grid center lands there
    private const float GridMiddleLane = 1.5f;
    private const float GridMiddleLayer = 1f;

    private GameObject _baseCube = null!;
    // The cube's rotation within the whole prefab: faces the player with a down-pointing arrow
    private Quaternion _cubeRotation;
    // Where NoteCube sits under a note's root, e.g. "Parent/NoteCube", to find it on live notes cheaply
    private string _cubePath = null!;
    // Our own copy, shared by every cut plane; destroyed on Dispose
    private Material _cutPlaneMaterial = null!;
    private static readonly Color CutPlaneColor = new Color(0f, 1f, 0f, 0.35f);
    // Our own copy, shared by every plane border and slice outline; destroyed on Dispose.
    // White, so each line's own (vertex) color shows unchanged.
    private Material _cutLineMaterial = null!;
    private static readonly Color CutLineColor = Color.white;
    // Cut distance from the note's center at which Beat Saber's accuracy score reaches 0, in meters
    private const float MaxCutDistance = 0.3f;
    private const int MaxAccuracyScore = 15;
    // Cut color by accuracy score: the first entry whose minimum the score reaches.
    // One solid color per band, so neighboring scores never blend into similar shades.
    private static readonly (int MinScore, Color Color)[] ScoreColors =
    [
        (15, Color.white),
        (13, Color.magenta),
        (10, Color.cyan),
        (7, Color.green),
        (4, new Color(1f, 0.5f, 0f)), // orange
        (0, Color.red),
    ];
    // Wall shader properties: base color, and an extra additive color that makes walls glow
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int AddColorId = Shader.PropertyToID("_AddColor");
    private ObjectPool<SVNote> _notePool = null!;
    // The pool forgets notes while they're taken out, so track them to clean up on Dispose
    private readonly List<SVNote> _activeNotes = new List<SVNote>();
    // The note currently shown in each grid slot (lane, layer), so a new cut there replaces it
    private readonly Dictionary<(int Lane, int Layer), SVNote> _notesBySlot = new Dictionary<(int Lane, int Layer), SVNote>();

    /// <summary>
    /// Zenject calls IInitializable.Initialize on the first frame the object is created a single time
    /// </summary>
    public void Initialize()
    {
        Plugin.Log.Info($"{nameof(SVGameController)} initialized");

        MeshFilter? noteCubeFilter = _gameNoteController.gameObject
            .GetComponentsInChildren<MeshFilter>(includeInactive: true)
            .FirstOrDefault(meshFilter => meshFilter.name == "NoteCube");
        if (noteCubeFilter == null)
        {
            Plugin.Log.Error("NoteCube not found in the note prefab");
            return;
        }
        _baseCube = noteCubeFilter.gameObject;
        // World rotation, not local: the cube's local turn is cancelled by its parent's, which a copy doesn't have
        _cubeRotation = _baseCube.transform.rotation;
        _cubePath = GetPathFrom(_gameNoteController.transform, _baseCube.transform);
        Material noteMaterial = _baseCube.GetComponent<MeshRenderer>().sharedMaterial;
        _cutPlaneMaterial = CreateCutPlaneMaterial(noteMaterial);
        _cutLineMaterial = CreateCutLineMaterial(noteMaterial);

        _notePool = new ObjectPool<SVNote>(CreatePooledNote, OnGetNote, OnReleaseNote, OnDestroyNote);
        _beatmapObjectManager.noteWasCutEvent += OnNoteCut;
    }

    private void OnNoteCut(NoteController noteController, in NoteCutInfo noteCutInfo)
    {
        NoteData noteData = noteController.noteData;
        // Bombs are cut too, but have no note color
        if (noteData.colorType == ColorType.None)
        {
            return;
        }

        Vector3 gridCenter = new Vector3(_config.GridCenterX, _config.GridCenterY, _config.GridCenterZ);
        Vector3 position = gridCenter + new Vector3(
            (noteData.lineIndex - GridMiddleLane) * _config.Spacing,
            ((int)noteData.noteLineLayer - GridMiddleLayer) * _config.Spacing,
            0f);
        // Spin around the axis facing the player, matching the note's cut direction
        Quaternion rotation = Quaternion.Euler(0f, 0f, noteData.cutDirection.RotationAngle()) * _cubeRotation;

        Color color = _colorManager.ColorForType(noteData.colorType);
        color.a = DefaultColorAlpha;
        SVNote note = SpawnNote((noteData.lineIndex, (int)noteData.noteLineLayer), position, rotation, color);
        // Set on every spawn: a pooled note may last have shown the other symbol
        note.SetDirectional(noteData.cutDirection != NoteCutDirection.Any);

        // The live note's cube: same hierarchy as the prefab, so same path
        Transform? liveCube = noteController.transform.Find(_cubePath);
        if (liveCube == null)
        {
            Plugin.Log.Debug($"No {_cubePath} on cut note {noteController.name}");
            return;
        }

        // Re-express the world-space cut in the live cube's own space; the display copy shares that space
        Vector3 localizedCutPoint = liveCube.InverseTransformPoint(noteCutInfo.cutPoint);
        Vector3 localizedCutNormal = liveCube.InverseTransformDirection(noteCutInfo.cutNormal);
        Vector3 localizedSaberDir = liveCube.InverseTransformDirection(noteCutInfo.saberDir);
        note.SetCut(localizedCutPoint, localizedCutNormal, localizedSaberDir);
        if (_config.ColorCutsEnabled)
        {
            note.SetCutColor(ColorForScore(AccuracyScore(noteCutInfo.cutDistanceToCenter)));
        }
        else
        {
            note.SetCutColor(CutPlaneColor);
        }
    }

    /// <summary>
    /// The accuracy part of a cut's score (0-15), computed the same way as Beat Saber
    /// </summary>
    private static int AccuracyScore(float cutDistanceToCenter)
    {
        return Mathf.RoundToInt(MaxAccuracyScore * (1f - Mathf.Clamp01(cutDistanceToCenter / MaxCutDistance)));
    }

    private static Color ColorForScore(int score)
    {
        foreach ((int minScore, Color color) in ScoreColors)
        {
            if (score >= minScore)
            {
                return color;
            }
        }
        return ScoreColors[ScoreColors.Length - 1].Color;
    }

    /// <summary>
    /// A translucent material for cut planes, copied from the game's walls: Beat Saber's renderer draws
    /// ordinary alpha-blended shaders (GameUISprite, Sprites/Default) fully opaque, but walls are made for it.
    /// Falls back to an opaque copy of opaqueFallback, which is known to render.
    /// </summary>
    private Material CreateCutPlaneMaterial(Material opaqueFallback)
    {
        Material? wallCore = FindWallCoreMaterial();
        Material material;
        if (wallCore != null)
        {
            material = new Material(wallCore);
        }
        else
        {
            Plugin.Log.Warn("Wall material not found; cut planes will be opaque");
            material = new Material(opaqueFallback);
        }
        material.SetColor(ColorId, CutPlaneColor);
        // No extra glow on top of the base color
        material.SetColor(AddColorId, Color.clear);
        return material;
    }

    /// <summary>
    /// An opaque material for outline lines. Sprites/Default renders (opaque) here and suits LineRenderer;
    /// falls back to a copy of opaqueFallback.
    /// </summary>
    private static Material CreateCutLineMaterial(Material opaqueFallback)
    {
        Shader? sprite = Shader.Find("Sprites/Default");
        Material material = sprite != null ? new Material(sprite) : new Material(opaqueFallback);
        material.color = CutLineColor;
        return material;
    }

    /// <summary>
    /// The material of the wall prefab's translucent core box (StretchableObstacle._obstacleCore)
    /// </summary>
    private Material? FindWallCoreMaterial()
    {
        if (_obstaclePrefab == null)
        {
            return null;
        }
        StretchableObstacle? stretchable = _obstaclePrefab.GetComponentInChildren<StretchableObstacle>(includeInactive: true);
        if (stretchable == null)
        {
            return null;
        }
        object? core = typeof(StretchableObstacle)
            .GetField("_obstacleCore", BindingFlags.NonPublic | BindingFlags.Instance)?
            .GetValue(stretchable);
        Renderer? coreRenderer = (core as Component)?.GetComponent<Renderer>();
        Plugin.Log.Debug($"Wall core: {(core as Component)?.name}, material: {coreRenderer?.sharedMaterial?.name}");
        return coreRenderer?.sharedMaterial;
    }

    /// <summary>
    /// The Transform.Find path of child below root, e.g. "Parent/NoteCube"
    /// </summary>
    private static string GetPathFrom(Transform root, Transform child)
    {
        var names = new List<string>();
        for (Transform? current = child; current != null && current != root; current = current.parent)
        {
            names.Add(current.name);
        }
        names.Reverse();
        return string.Join("/", names);
    }

    private SVNote SpawnNote((int Lane, int Layer) slot, Vector3 position, Quaternion rotation, Color color)
    {
        // A new cut in the same slot replaces whatever is still showing there
        if (_notesBySlot.TryGetValue(slot, out SVNote previous))
        {
            DespawnNote(previous);
        }

        SVNote note = _notePool.Get();
        note.Place(position, rotation);
        note.SetColor(color);
        note.SpawnTime = _audioTimeSource.songTime;
        note.Slot = slot;
        _activeNotes.Add(note);
        _notesBySlot[slot] = note;
        return note;
    }

    public void Tick()
    {
        // Song time stops while the game is paused, so notes freeze mid-fade instead of disappearing
        float now = _audioTimeSource.songTime;

        // Notes share one lifetime, so they expire in spawn order: stop at the first one still alive
        while (_activeNotes.Count > 0 && _activeNotes[0].SpawnTime + _config.NoteLifetime < now)
        {
            DespawnNote(_activeNotes[0]);
        }

        if (_config.FadeEnabled)
        {
            foreach (SVNote note in _activeNotes)
            {
                note.SetProgress((now - note.SpawnTime) / _config.NoteLifetime);
            }
        }
    }

    private void DespawnNote(SVNote note)
    {
        _activeNotes.Remove(note);
        _notesBySlot.Remove(note.Slot);
        _notePool.Release(note);
    }

    private SVNote CreatePooledNote()
    {
        GameObject copy = UnityEngine.Object.Instantiate(_baseCube);
        copy.transform.localScale *= _config.NoteScale;
        SVNote note = copy.AddComponent<SVNote>();
        note.Init(_cutPlaneMaterial, _cutLineMaterial, _config);
        return note;
    }

    // Pooled notes stay hidden until handed out. Animation state resets will go here too.
    private void OnGetNote(SVNote note)
    {
        note.gameObject.SetActive(true);
        note.HideCut();
        // A reused note may have been mid-fade when released
        note.SetVisibility(1f);
    }

    private void OnReleaseNote(SVNote note)
    {
        note.gameObject.SetActive(false);
    }

    private void OnDestroyNote(SVNote note)
    {
        // Unloading the map's scene may have destroyed it already; Unity's == treats that as null
        if (note != null)
        {
            UnityEngine.Object.Destroy(note.gameObject);
        }
    }

    /// <summary>
    /// Zenject calls IDisposable.Dispose when, in this case, the map unloads
    /// </summary>
    public void Dispose()
    {
        _beatmapObjectManager.noteWasCutEvent -= OnNoteCut;
        foreach (SVNote note in _activeNotes.ToArray())
        {
            DespawnNote(note);
        }
        // Destroys every note now sitting in the pool
        _notePool?.Clear();
        if (_cutPlaneMaterial != null)
        {
            UnityEngine.Object.Destroy(_cutPlaneMaterial);
        }
        if (_cutLineMaterial != null)
        {
            UnityEngine.Object.Destroy(_cutLineMaterial);
        }
        Plugin.Log.Debug($"{nameof(SVGameController)} disposed");
    }
}
