using System.Collections.Generic;
using System.Linq;

namespace SliceVisualizer3D.Core;

using System;
using UnityEngine;
using Zenject;

internal class SVGameController : IInitializable, IDisposable
{
    [Inject]
    private readonly ColorSchemesSettings colorSchemesSettings = null!;
    [Inject(Id = "SVNotePrefab")] private GameNoteController _gnc = null!;
    
    private readonly List<GameObject> notePool = new List<GameObject>();
    
    [SerializeField]
    private float _defaultColorAlpha = 1f;
    private static readonly int _colorId = Shader.PropertyToID("_Color");
    
    [Inject]
    private readonly ColorManager _colorManager = null!;
    
    

    /// <summary>
    /// Zenject calls IInitializable.Initialize on the first frame the object is created a single time 
    /// </summary>
    public void Initialize()
    {
        Plugin.Log.Info($"{nameof(SVGameController)} initialized");

        var selectedColorScheme = colorSchemesSettings.GetSelectedColorScheme();

        // Logs info about the player's current color scheme
        Plugin.Log.Info(FormatColorScheme(selectedColorScheme));
        MeshFilter[] meshfilters = _gnc.gameObject.GetComponentsInChildren<MeshFilter>(includeInactive: true);
        GameObject cube =  meshfilters.Where(meshFilter => meshFilter.name == "NoteCube").First().gameObject;
        GameObject newCube = UnityEngine.Object.Instantiate(cube);
        /*
        GameObject a = new  GameObject();
           MeshFilter mf = a.AddComponent<MeshFilter>();
        mf.sharedMesh = meshfilters.Where(meshFilter => meshFilter.name == "NoteCube").First().sharedMesh;
        MeshRenderer[] meshRenderers = _gnc.gameObject.GetComponentsInChildren<MeshRenderer>(includeInactive: true);
        MeshRenderer mr = a.AddComponent<MeshRenderer>();
        mr.sharedMaterial = meshRenderers.Where(meshFilter => meshFilter.name == "NoteCube").First().sharedMaterial;
        Plugin.Log.Info(mr.bounds.extents.ToString());
        //Plugin.Log.Info($"{meshfilters.Where(meshFilter => meshFilter.name == "NormalGameNote").First().transform.parent}");
        */

        newCube.transform.position = new Vector3(0, 1.5f, 2);
        newCube.SetActive(true);
        newCube.transform.Rotate(new Vector3(90, 0, 0));

        string[] exclude = ["NoteArrow", "NoteArrowGlow"];
        MaterialPropertyBlockController[] _materialPropertyBlockControllers = newCube.gameObject.GetComponentsInChildren<MaterialPropertyBlockController>().Where(mpbc => !exclude.Contains(mpbc.name)).ToArray();
        Plugin.Log.Info($"block controllers: {_materialPropertyBlockControllers.Length}");
        
        // Note arrow vs dot is already copied over in the model
        Color _noteColor = this._colorManager.ColorForType(ColorType.ColorA);
        _noteColor.a = this._defaultColorAlpha;
        foreach (MaterialPropertyBlockController propertyBlockController in _materialPropertyBlockControllers)
        {
            propertyBlockController.materialPropertyBlock.SetColor(SVGameController._colorId, _noteColor);
            propertyBlockController.ApplyChanges();
        }
        
        this.notePool.Add(newCube);
    }

    /// <summary>
    /// Zenject calls IDisposable.Dispose when, in this case, the application unloads
    /// </summary>
    public void Dispose()
    {
        foreach (var go in notePool)
        {
            UnityEngine.Object.Destroy(go);
        }
        Plugin.Log.Debug($"{nameof(SVGameController)} disposed");
    }

    private static string FormatColorScheme(ColorScheme colorScheme) =>
        "Displaying the currently selected color scheme:\n" +
        "--------------|-------------------\n" +
        $"Left Saber:    {ToRGBString(colorScheme.saberAColor)}\n" +
        $"Right Saber:   {ToRGBString(colorScheme.saberBColor)}\n" +
        $"Walls Color:   {ToRGBString(colorScheme.obstaclesColor)}\n" +
        $"Env Color A:   {ToRGBString(colorScheme.environmentColor0)}\n" +
        $"Env Color B:   {ToRGBString(colorScheme.environmentColor1)}\n" +
        $"Env Color W:   {ToRGBString(colorScheme.environmentColorW)}\n" +
        $"Boost Color A: {ToRGBString(colorScheme.environmentColor0Boost)}\n" +
        $"Boost Color B: {ToRGBString(colorScheme.environmentColor1Boost)}\n" +
        $"Boost Color W: {ToRGBString(colorScheme.environmentColorWBoost)}";

    private static string ToRGBString(Color color) => $"{color.r:F3}, {color.g:F3}, {color.b:F3}";
}
