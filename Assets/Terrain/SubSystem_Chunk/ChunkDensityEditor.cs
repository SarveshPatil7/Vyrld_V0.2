using System;
using System.Collections.Generic;
using UnityEngine;
using WorldOfKamish.Terrain;

[DisallowMultipleComponent]
[RequireComponent(typeof(ChunkManager), typeof(ChunkSettings))]
public sealed class ChunkDensityEditor : MonoBehaviour {

    private ChunkManager manager;
    private ChunkSettings settings;
    private ChunkStore store;

    private readonly TerrainMesher mesher = new TerrainMesher();

    private readonly Dictionary<Vector3Int, Chunk> editChunks = new();
    private readonly HashSet<Vector3Int> processedBoundarySamples = new();

    [Header("Manual Sample Editing")]

    [SerializeField]
    private Vector3Int sampleToEdit;

    [SerializeField, Range(-127, 127)]
    private int sampleDensity;

    [ContextMenu("Set Global Sample Density")]
    public void SetGlobalSampleDensity() {
        if (!Application.isPlaying)
            throw new InvalidOperationException("Enter Play Mode first.");

        int rebuilt = ApplyDensityEdit(
        sampleToEdit, sampleToEdit,
        (sample, currentDensity) => sampleDensity);

        Debug.Log($"Edited sample {sampleToEdit}. Rebuilt {rebuilt} chunks.");
    }

    private void Awake() {
        manager = GetComponent<ChunkManager>();
        settings = GetComponent<ChunkSettings>();
        store = GetComponent<ChunkStore>();
    }

    public int ApplyDensityEdit(Vector3Int minSample, Vector3Int maxSample, Func<Vector3Int, sbyte, int> evaluateDensity) {
        if (evaluateDensity == null)
            throw new ArgumentNullException(nameof(evaluateDensity));

        if (minSample.x > maxSample.x ||
            minSample.y > maxSample.y ||
            minSample.z > maxSample.z)
            throw new ArgumentException("Invalid sample bounds.");

        editChunks.Clear();
        processedBoundarySamples.Clear();

        try {
            ResolveAffectedChunks(minSample, maxSample);

            foreach (Chunk chunk in editChunks.Values) {
                EditChunkSamples(chunk, minSample, maxSample, evaluateDensity);
            }

            int rebuilt = 0;

            foreach (Chunk chunk in editChunks.Values) {
                if (!chunk.NeedsMeshRebuild)
                    continue;

                chunk.RebuildMesh(mesher);
                rebuilt++;
            }

            return rebuilt;
        }
        finally {
            editChunks.Clear();
            processedBoundarySamples.Clear();
        }
    }

    private void ResolveAffectedChunks(Vector3Int minSample, Vector3Int maxSample) {
        int cells = settings.CellsPerAxis;

        GetSampleOwners(minSample, cells, out Vector3Int first, out _);
        GetSampleOwners(maxSample, cells, out _, out Vector3Int last);

        for (int z = first.z; z <= last.z; z++) {
            for (int y = first.y; y <= last.y; y++) {
                for (int x = first.x; x <= last.x; x++) {

                    Vector3Int coordinate = new Vector3Int(x, y, z);

                    if (!manager.TryGetChunk(coordinate, out Chunk chunk)) {
                        if (!store.HasChunk(coordinate))
                            continue;

                        chunk = manager.LoadSavedChunk(coordinate);
                    }

                    if (chunk.Density.CellsPerAxis != cells)
                        throw new InvalidOperationException(
                            "Chunk resolution does not match ChunkSettings.");

                    editChunks.Add(coordinate, chunk);
                }
            }
        }
    }

    private void EditChunkSamples(Chunk chunk, Vector3Int minSample, Vector3Int maxSample, Func<Vector3Int, sbyte, int> evaluateDensity) {
        int cells = settings.CellsPerAxis;

        Vector3Int origin = chunk.Coordinate * cells;

        Vector3Int localMin = Vector3Int.Max(Vector3Int.zero, minSample - origin);
        Vector3Int localMax = Vector3Int.Min(Vector3Int.one * cells, maxSample - origin);

        for (int z = localMin.z; z <= localMax.z; z++) {
            for (int y = localMin.y; y <= localMax.y; y++) {
                for (int x = localMin.x; x <= localMax.x; x++) {

                    Vector3Int globalSample = origin + new Vector3Int(x, y, z);

                    bool isBoundary =
                        x == 0 || x == cells ||
                        y == 0 || y == cells ||
                        z == 0 || z == cells;

                    if (isBoundary && !processedBoundarySamples.Add(globalSample))
                        continue;

                    sbyte currentDensity = chunk.Density.Get(x, y, z);

                    int newDensity = Mathf.Clamp(
                        evaluateDensity(globalSample, currentDensity),
                        -ChunkDensityData.DensityLimit,
                        ChunkDensityData.DensityLimit);

                    if (newDensity == currentDensity)
                        continue;

                    if (isBoundary) {
                        WriteSharedSample(globalSample, newDensity);
                    }
                    else {
                        chunk.Density.Set(x, y, z, newDensity);
                    }
                }
            }
        }
    }

    private void WriteSharedSample(Vector3Int globalSample, int density) {
        int cells = settings.CellsPerAxis;

        GetSampleOwners(globalSample, cells, out Vector3Int first, out Vector3Int last);

        for (int z = first.z; z <= last.z; z++) {
            for (int y = first.y; y <= last.y; y++) {
                for (int x = first.x; x <= last.x; x++) {

                    Vector3Int coordinate = new Vector3Int(x, y, z);

                    if (!editChunks.TryGetValue(coordinate, out Chunk chunk))
                        continue;

                    Vector3Int local = globalSample - coordinate * cells;

                    chunk.Density.Set(local.x, local.y, local.z, density);
                }
            }
        }
    }

    public bool TryGetDensity(Vector3Int globalSample, out sbyte density) {
        int cells = settings.CellsPerAxis;

        GetSampleOwners(globalSample, cells, out Vector3Int first, out Vector3Int last);

        for (int z = last.z; z >= first.z; z--) {
            for (int y = last.y; y >= first.y; y--) {
                for (int x = last.x; x >= first.x; x--) {

                    Vector3Int coordinate = new Vector3Int(x, y, z);

                    if (!manager.TryGetChunk(coordinate, out Chunk chunk))
                        continue;

                    Vector3Int local = globalSample - coordinate * cells;

                    density = chunk.Density.Get(local.x, local.y, local.z);

                    return true;
                }
            }
        }

        density = 0;
        return false;
    }

    private static void GetSampleOwners(Vector3Int sample, int cells, out Vector3Int first, out Vector3Int last) {
        last = new Vector3Int(
            FloorDivide(sample.x, cells),
            FloorDivide(sample.y, cells),
            FloorDivide(sample.z, cells));

        first = last;

        if (sample.x % cells == 0)
            first.x--;

        if (sample.y % cells == 0)
            first.y--;

        if (sample.z % cells == 0)
            first.z--;
    }

    private static int FloorDivide(int value, int divisor) {
        int quotient = value / divisor;

        if (value % divisor < 0)
            quotient--;

        return quotient;
    }

    public void InheritBoundarySamples(Vector3Int coordinate, ChunkDensityData density) {
        int cells = density.CellsPerAxis;

        var inheritedSamples = new HashSet<Vector3Int>();

        for (int z = -1; z <= 1; z++) {
            for (int y = -1; y <= 1; y++) {
                for (int x = -1; x <= 1; x++) {

                    Vector3Int offset = new Vector3Int(x, y, z);

                    if (offset == Vector3Int.zero)
                        continue;

                    Vector3Int neighbourCoord = coordinate + offset;

                    ChunkDensityData neighbourDensity;

                    if (manager.TryGetChunk(neighbourCoord, out Chunk neighbour)) {
                        neighbourDensity = neighbour.Density;
                    }
                    else if (store.HasChunk(neighbourCoord)) {
                        neighbourDensity = store.LoadChunk(neighbourCoord);
                    }
                    else {
                        continue;
                    }

                    if (neighbourDensity.CellsPerAxis != cells)
                        throw new InvalidOperationException(
                            "Neighbouring chunk resolution does not match.");

                    CopySharedBoundary(density, neighbourDensity, offset, inheritedSamples);
                }
            }
        }
    }

    private static void CopySharedBoundary(ChunkDensityData density, ChunkDensityData neighbour, Vector3Int offset, HashSet<Vector3Int> inheritedSamples) {
        int cells = density.CellsPerAxis;

        Vector3Int first = new Vector3Int(
        offset.x > 0 ? cells : 0,
        offset.y > 0 ? cells : 0,
        offset.z > 0 ? cells : 0);

        Vector3Int last = new Vector3Int(
        offset.x < 0 ? 0 : cells,
        offset.y < 0 ? 0 : cells,
        offset.z < 0 ? 0 : cells);

        for (int z = first.z; z <= last.z; z++) {
            for (int y = first.y; y <= last.y; y++) {
                for (int x = first.x; x <= last.x; x++) {

                    Vector3Int local = new Vector3Int(x, y, z);
                    Vector3Int neighbourLocal = local - offset * cells;

                    sbyte value = neighbour.Get(
                    neighbourLocal.x, neighbourLocal.y, neighbourLocal.z);

                    if (!inheritedSamples.Add(local)) {
                        if (density.Get(x, y, z) != value)
                            throw new InvalidOperationException(
                                "Existing neighbours disagree at a shared sample.");

                        continue;
                    }

                    density.Set(x, y, z, value);
                }
            }
        }
    }
}