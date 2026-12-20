using System;
using TMPro;
using UnityEngine;
using WorldOfKamish.Terrain;

[DisallowMultipleComponent]
[RequireComponent(typeof(ChunkSettings))]
public sealed class ChunkCreator : MonoBehaviour {
    [Header("Rendering")]

    [SerializeField]
    private Material terrainMaterial;

    [Header("New Chunk")]

    [SerializeField]
    private float flatSurfaceHeight = 8f;

    [SerializeField, Min(0.01f)]
    private float densityUnitsPerCell = 32f;

    private readonly TerrainMesher mesher =
        new TerrainMesher();

    public Chunk CreateFlatChunk(Vector3Int coordinate) {
        ChunkSettings settings = GetComponent<ChunkSettings>();

        ChunkDensityEditor editor = GetComponent<ChunkDensityEditor>();

        if (editor == null)
            throw new InvalidOperationException("ChunkDensityEditor is required for boundary inheritance.");

        var density = new ChunkDensityData(settings.CellsPerAxis);

        int originSampleY = coordinate.y * settings.CellsPerAxis;

        FlatTerrainGenerator.Fill(
            density,
            originSampleY,
            settings.CellSize,
            flatSurfaceHeight,
            densityUnitsPerCell);

        editor.InheritBoundarySamples(coordinate, density);

        Chunk chunk = CreateChunk(coordinate, density);

        chunk.MarkChanged();

        return chunk;
    }

    public Chunk CreateChunk(
        Vector3Int coordinate,
        ChunkDensityData density) {
        if (density == null)
            throw new ArgumentNullException(nameof(density));

        if (terrainMaterial == null) {
            throw new InvalidOperationException(
                "Assign a terrain material to ChunkCreator.");
        }

        ChunkSettings settings =
            GetComponent<ChunkSettings>();

        if (density.CellsPerAxis !=
            settings.CellsPerAxis) {
            throw new InvalidOperationException(
                "Chunk density dimensions do not match ChunkSettings.");
        }

        var chunkObject =
            new GameObject(
                $"Chunk ({coordinate.x}, " +
                $"{coordinate.y}, " +
                $"{coordinate.z})");

        chunkObject.transform.SetParent(
            transform,
            false);

        try {
            Chunk chunk =
                chunkObject.AddComponent<Chunk>();

            chunk.Initialize(
                coordinate,
                density,
                settings.CellSize,
                terrainMaterial,
                mesher);

            return chunk;
        }
        catch {
            if (Application.isPlaying)
                Destroy(chunkObject);
            else
                DestroyImmediate(chunkObject);

            throw;
        }
    }

    private void OnValidate() {
        if (float.IsNaN(flatSurfaceHeight) ||
            float.IsInfinity(flatSurfaceHeight)) {
            flatSurfaceHeight = 8f;
        }

        if (float.IsNaN(densityUnitsPerCell) ||
            float.IsInfinity(densityUnitsPerCell)) {
            densityUnitsPerCell = 32f;
        }

        densityUnitsPerCell =
            Mathf.Max(
                0.01f,
                densityUnitsPerCell);
    }
}