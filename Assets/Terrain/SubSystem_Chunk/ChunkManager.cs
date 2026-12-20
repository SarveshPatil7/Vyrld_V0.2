using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(ChunkSelectionState))]
[RequireComponent(typeof(ChunkCreator))]
[RequireComponent(typeof(ChunkStore))]
[RequireComponent(typeof(ChunkBoundaryValidator))]
public sealed class ChunkManager : MonoBehaviour {
    private readonly Dictionary<Vector3Int, Chunk> chunks =
        new Dictionary<Vector3Int, Chunk>();

    public IReadOnlyDictionary<Vector3Int, Chunk> Chunks => chunks;

    public int LoadedChunkCount => chunks.Count;

    public bool TryGetChunk(Vector3Int coordinate, out Chunk chunk) {
        return chunks.TryGetValue(coordinate, out chunk);
    }

    [ContextMenu("Create Selected Flat Chunk")]
    public void CreateSelectedChunk() {
        RequirePlayMode();

        Vector3Int coordinate = GetComponent<ChunkSelectionState>().SelectedChunk;

        CreateNewChunk(coordinate);
    }

    public Chunk CreateNewChunk(
        Vector3Int coordinate) {
        if (chunks.ContainsKey(coordinate)) {
            throw new InvalidOperationException($"Chunk {coordinate} is already loaded.");
        }

        ChunkStore store = GetComponent<ChunkStore>();

        if (store.HasChunk(coordinate)) {
            throw new InvalidOperationException($"A saved chunk already exists at {coordinate}. " + "Load it instead of creating a new chunk.");
        }

        Chunk chunk =
            GetComponent<ChunkCreator>().CreateFlatChunk(coordinate);

        chunks.Add(coordinate, chunk);

        return chunk;
    }

    public int CreateChunks(IEnumerable<Vector3Int> coordinates) {
        if (coordinates == null)
            throw new ArgumentNullException(nameof(coordinates));

        ChunkStore store = GetComponent<ChunkStore>();

        int created = 0;

        foreach (Vector3Int coordinate in coordinates) {
            if (chunks.ContainsKey(coordinate))
                continue;

            if (store.HasChunk(coordinate))
                continue;

            CreateNewChunk(coordinate);
            created++;
        }

        return created;
    }

    public Chunk LoadSavedChunk(
        Vector3Int coordinate) {
        if (chunks.ContainsKey(coordinate)) {
            throw new InvalidOperationException(
                $"Chunk {coordinate} is already loaded.");
        }

        ChunkDensityData density =
            GetComponent<ChunkStore>().LoadChunk(coordinate);

        Chunk chunk =
            GetComponent<ChunkCreator>().CreateChunk(coordinate, density);

        chunks.Add(coordinate, chunk);

        return chunk;
    }

    [ContextMenu("Load All Saved Chunks")]
    public void LoadAllSavedChunks() {
        RequirePlayMode();

        ClearLoadedChunks();

        Dictionary<Vector3Int, ChunkDensityData> saved =
            GetComponent<ChunkStore>().LoadAllChunks();

        try {
            foreach (var entry in saved) {
                Chunk chunk =GetComponent<ChunkCreator>().CreateChunk(entry.Key, entry.Value);

                chunks.Add(entry.Key, chunk);
            }
        }
        catch {
            ClearLoadedChunks();
            throw;
        }
    }

    public void SaveLoadedChunk(Vector3Int coordinate) {
        if (!chunks.TryGetValue(coordinate, out Chunk chunk)) {
            throw new InvalidOperationException($"Chunk {coordinate} is not loaded.");
        }

        if (!chunk.IsChanged)
            return;

        GetComponent<ChunkStore>().SaveChunk(chunk);
    }

    [ContextMenu("Save All Dirty Chunks")]
    public void SaveAllDirtyChunks() {
        RequirePlayMode();

        ChunkStore store = GetComponent<ChunkStore>();

        foreach (Chunk chunk in chunks.Values) {
            if (chunk == null ||!chunk.IsChanged) {
                continue;
            }

            store.SaveChunk(chunk);
        }
    }

    public void UnloadChunk(Vector3Int coordinate) {
        if (!chunks.TryGetValue(coordinate, out Chunk chunk)) {
            return;
        }

        chunks.Remove(coordinate);

        DestroyChunkObject(chunk);
    }

    public void DeleteChunk(Vector3Int coordinate) {
        UnloadChunk(coordinate);

        GetComponent<ChunkStore>().DeleteChunk(coordinate);
    }

    [ContextMenu("Clear Loaded Chunks")]
    public void ClearLoadedChunks() {
        foreach (Chunk chunk in chunks.Values) {
            DestroyChunkObject(chunk);
        }

        chunks.Clear();
    }

    [ContextMenu("Validate Shared Boundaries")]
    public void ValidateBoundaries() {
        GetComponent<ChunkBoundaryValidator>().Validate(chunks);
    }

    private static void DestroyChunkObject(
        Chunk chunk) {
        if (chunk == null)
            return;

        chunk.gameObject.SetActive(false);
        chunk.ReleaseMesh();

        if (Application.isPlaying)
            Destroy(chunk.gameObject);
        else
            DestroyImmediate(chunk.gameObject);
    }

    [ContextMenu("Delete Selected Chunk")]
    public void DeleteSelectedChunk() {
        RequirePlayMode();

        Vector3Int coordinate = GetComponent<ChunkSelectionState>().SelectedChunk;

        DeleteChunk(coordinate);
    }

    private static void RequirePlayMode() {
        if (!Application.isPlaying) {
            throw new InvalidOperationException(
                "Enter Play mode first.");
        }
    }

    private void OnDestroy() {
        ClearLoadedChunks();
    }
}