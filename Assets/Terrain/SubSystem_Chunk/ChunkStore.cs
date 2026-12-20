using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(ChunkSettings))]
public sealed class ChunkStore : MonoBehaviour {
    public string StoragePath =>
        Path.Combine(
            Application.persistentDataPath,
            "TerrainChunks");

    public bool HasChunk(
        Vector3Int coordinate) {
        return File.Exists(
            ChunkPath(coordinate));
    }

    public void SaveChunk(
        Chunk chunk) {
        if (chunk == null)
            throw new ArgumentNullException(nameof(chunk));

        if (chunk.Density == null) {
            throw new InvalidOperationException(
                $"Chunk {chunk.Coordinate} has no density data.");
        }

        ChunkSettings settings =
            GetComponent<ChunkSettings>();

        if (chunk.Density.CellsPerAxis !=
            settings.CellsPerAxis) {
            throw new InvalidOperationException(
                $"Chunk {chunk.Coordinate} does not match ChunkSettings.");
        }

        Directory.CreateDirectory(
            StoragePath);

        ChunkSerializer.Write(
            ChunkPath(chunk.Coordinate),
            chunk.Coordinate,
            chunk.Density);

        chunk.MarkSaved();
    }

    public ChunkDensityData LoadChunk(
        Vector3Int coordinate) {
        string path =
            ChunkPath(coordinate);

        if (!File.Exists(path)) {
            throw new FileNotFoundException(
                $"Saved chunk {coordinate} does not exist.",
                path);
        }

        ChunkDensityData data =
            ChunkSerializer.Read(
                path,
                out Vector3Int storedCoordinate);

        if (storedCoordinate != coordinate) {
            throw new InvalidDataException(
                $"Chunk file coordinate does not match {coordinate}.");
        }

        ValidateDensity(
            coordinate,
            data);

        return data;
    }

    public Dictionary<Vector3Int, ChunkDensityData>
        LoadAllChunks() {
        var result =
            new Dictionary<
                Vector3Int,
                ChunkDensityData>();

        if (!Directory.Exists(StoragePath))
            return result;

        string[] files =
            Directory.GetFiles(
                StoragePath,
                "*.chunk",
                SearchOption.TopDirectoryOnly);

        Array.Sort(
            files,
            StringComparer.Ordinal);

        foreach (string path in files) {
            ChunkDensityData data =
                ChunkSerializer.Read(
                    path,
                    out Vector3Int coordinate);

            ValidateDensity(
                coordinate,
                data);

            if (result.ContainsKey(coordinate)) {
                throw new InvalidDataException(
                    $"Duplicate saved chunk coordinate {coordinate}.");
            }

            result.Add(
                coordinate,
                data);
        }

        return result;
    }

    public void DeleteChunk(
        Vector3Int coordinate) {
        string path =
            ChunkPath(coordinate);

        if (File.Exists(path))
            File.Delete(path);
    }

    [ContextMenu("Print Chunk Storage Folder")]
    private void PrintStorageFolder() {
        Debug.Log(
            StoragePath,
            this);
    }

    private void ValidateDensity(
        Vector3Int coordinate,
        ChunkDensityData data) {
        ChunkSettings settings =
            GetComponent<ChunkSettings>();

        if (data.CellsPerAxis !=
            settings.CellsPerAxis) {
            throw new InvalidDataException(
                $"Saved chunk {coordinate} uses " +
                $"{data.CellsPerAxis} cells per axis, " +
                $"but ChunkSettings uses " +
                $"{settings.CellsPerAxis}.");
        }
    }

    private string ChunkPath(
        Vector3Int coordinate) {
        string filename =
            $"{coordinate.x}_" +
            $"{coordinate.y}_" +
            $"{coordinate.z}.chunk";

        return Path.Combine(
            StoragePath,
            filename);
    }
}