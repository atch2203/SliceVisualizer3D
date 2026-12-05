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

    private const float DefaultColorAlpha = 1f;
    // Seconds a cut note stays on display
    private const float NoteLifetime = 1f;
    // Display notes' size relative to real notes
    private const float NoteScale = 0.5f;
    // Display grid: bottom-left slot (lane 0, layer 0), above and well behind the real note lanes
    private static readonly Vector3 DisplayOrigin = new Vector3(-0.525f, 2.3f, 6f);
    private const float SlotSpacing = 0.35f;

    private GameObject _baseCube = null!;
    // The cube's rotation within the whole prefab: faces the player with a down-pointing arrow
    private Quaternion _cubeRotation;
    // Where NoteCube sits under a note's root, e.g. "Parent/NoteCube", to find it on live notes cheaply
    private string _cubePath = null!;
    // Our own copy, shared by every cut plane; destroyed on Dispose
    private Material _cutPlaneMaterial = null!;
    private static readonly Color CutPlaneColor = new Color(0f, 1f, 0f, 0.35f);
    // Our own copy, shared by every plane border and slice outline; destroyed on Dispose
    private Material _cutLineMaterial = null!;
    private static readonly Color CutLineColor = new Color(0.3f, 1f, 0.3f, 1f);
    // Wall shader properties: base color, and an extra additive color that makes walls glow
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int AddColorId = Shader.PropertyToID("_AddColor");
    private ObjectPool<SVNote> _notePool = null!;
    // The pool forgets notes while they're taken out, so track them to clean up on Dispose
    private readonly List<SVNote> _activeNotes = new List<SVNote>();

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

        Vector3 position = DisplayOrigin + new Vector3(
            noteData.lineIndex * SlotSpacing,
            (int)noteData.noteLineLayer * SlotSpacing,
            0f);
        // Spin around the axis facing the player, matching the note's cut direction
        Quaternion rotation = Quaternion.Euler(0f, 0f, noteData.cutDirection.RotationAngle()) * _cubeRotation;

        Color color = _colorManager.ColorForType(noteData.colorType);
        color.a = DefaultColorAlpha;
        SVNote note = SpawnNote(position, rotation, color);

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
    /// The material of the wall prefab's translucent core box (StretchableObstacle._obstacleCore)
    /// </summary>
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

    private SVNote SpawnNote(Vector3 position, Quaternion rotation, Color color)
    {
        SVNote note = _notePool.Get();
        note.Place(position, rotation);
        note.SetColor(color);
        note.SpawnTime = Time.time;
        _activeNotes.Add(note);
        return note;
    }

    public void Tick()
    {
        // Notes share one lifetime, so they expire in spawn order: stop at the first one still alive
        while (_activeNotes.Count > 0 && _activeNotes[0].SpawnTime + NoteLifetime < Time.time)
        {
            DespawnNote(_activeNotes[0]);
        }
    }

    private void DespawnNote(SVNote note)
    {
        _activeNotes.Remove(note);
        _notePool.Release(note);
    }

    private SVNote CreatePooledNote()
    {
        GameObject copy = UnityEngine.Object.Instantiate(_baseCube);
        copy.transform.localScale *= NoteScale;
        SVNote note = copy.AddComponent<SVNote>();
        note.Init(_cutPlaneMaterial, _cutLineMaterial, NoteLifetime);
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
