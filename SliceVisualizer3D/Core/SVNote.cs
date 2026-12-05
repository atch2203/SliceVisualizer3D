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

    private MaterialPropertyBlockController[] _colorControllers = [];

    /// <summary>
    /// Time.time when this note was last handed out by the pool
    /// </summary>
    internal float SpawnTime { get; set; }

    /// <summary>
    /// Call once, right after adding this component to a fresh copy of the note cube
    /// </summary>
    internal void Init()
    {
        _colorControllers = GetComponentsInChildren<MaterialPropertyBlockController>(includeInactive: true)
            .Where(controller => !UncoloredParts.Contains(controller.name))
            .ToArray();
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
