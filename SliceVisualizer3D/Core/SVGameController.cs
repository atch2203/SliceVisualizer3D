using System;
using System.Collections.Generic;
using System.Linq;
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

    private const float DefaultColorAlpha = 1f;
    // Seconds a cut note stays on display
    private const float NoteLifetime = 1f;
    // Display grid: bottom-left slot (lane 0, layer 0), above and behind the real note lanes
    private static readonly Vector3 DisplayOrigin = new Vector3(-0.9f, 2.2f, 4f);
    private const float SlotSpacing = 0.6f;

    private GameObject _baseCube = null!;
    // The cube's rotation within the whole prefab: faces the player with a down-pointing arrow
    private Quaternion _cubeRotation;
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
        SpawnNote(position, rotation, color);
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
        SVNote note = copy.AddComponent<SVNote>();
        note.Init();
        return note;
    }

    // Pooled notes stay hidden until handed out. Animation state resets will go here too.
    private void OnGetNote(SVNote note)
    {
        note.gameObject.SetActive(true);
    }

    private void OnReleaseNote(SVNote note)
    {
        note.gameObject.SetActive(false);
    }

    private void OnDestroyNote(SVNote note)
    {
        UnityEngine.Object.Destroy(note.gameObject);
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
        Plugin.Log.Debug($"{nameof(SVGameController)} disposed");
    }
}
