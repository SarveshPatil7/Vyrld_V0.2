using System;
using UnityEngine;
using WorldOfKamish.Terrain;

[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]

public sealed class Chunk : MonoBehaviour {
    public Vector3Int Coordinate { get; private set; }
    public ChunkDensityData Density { get; private set; }
    public float SampleSpacing { get; private set; }

    private MeshCollider meshCollider;

    private ulong savedDensityRevision;
    private ulong meshedDensityRevision;
    private bool forceSave;

    public bool IsChanged => forceSave || (Density != null && Density.Revision != savedDensityRevision);

    public bool NeedsMeshRebuild => Density != null && (generatedMesh == null || Density.Revision != meshedDensityRevision);

    public int VertexCount => generatedMesh != null ? generatedMesh.vertexCount : 0;

    private Mesh generatedMesh;
    private MeshFilter meshFilter;

    public void Initialize(Vector3Int coordinate, ChunkDensityData density, float sampleSpacing, Material material, TerrainMesher mesher) {
        if (Density != null)
            throw new InvalidOperationException("This chunk has already been initialized.");

        if (density == null)
            throw new ArgumentNullException(nameof(density));

        if (mesher == null)
            throw new ArgumentNullException(nameof(mesher));

        if (material == null)
            throw new ArgumentNullException(nameof(material));

        if (sampleSpacing <= 0f || float.IsNaN(sampleSpacing) || float.IsInfinity(sampleSpacing))
            throw new ArgumentOutOfRangeException(nameof(sampleSpacing));

        Coordinate = coordinate;
        Density = density;
        SampleSpacing = sampleSpacing;

        savedDensityRevision = density.Revision;
        forceSave = false;

        float chunkSize = density.CellsPerAxis * sampleSpacing;

        transform.localPosition = (Vector3) coordinate * chunkSize;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        meshFilter = GetComponent<MeshFilter>();
        meshCollider = GetComponent<MeshCollider>();

        meshCollider.convex = false;

        GetComponent<MeshRenderer>().sharedMaterial = material;

        generatedMesh = new Mesh {
            name = $"Terrain Mesh {coordinate}"
        };

        RebuildMesh(mesher);
        meshFilter.sharedMesh = generatedMesh;
    }

    public void RebuildMesh(TerrainMesher mesher) {
        if (Density == null || generatedMesh == null)
            throw new InvalidOperationException(
                "Initialize the chunk before rebuilding it.");

        if (mesher == null)
            throw new ArgumentNullException(nameof(mesher));

        meshCollider.sharedMesh = null;

        mesher.Build(Density, SampleSpacing, generatedMesh);

        bool hasSurface = generatedMesh.vertexCount > 0;

        meshCollider.enabled = hasSurface;

        if (hasSurface)
            meshCollider.sharedMesh = generatedMesh;

        meshedDensityRevision = Density.Revision;
    }

    public void MarkChanged() {
        forceSave = true;
    }

    public void MarkSaved() {
        savedDensityRevision = Density.Revision;
        forceSave = false;
    }

    public void ReleaseMesh() {
        if (generatedMesh == null)
            return;

        if (meshCollider != null) {
            meshCollider.sharedMesh = null;
            meshCollider.enabled = false;
        }

        if (meshFilter != null &&
            meshFilter.sharedMesh == generatedMesh) {
            meshFilter.sharedMesh = null;
        }

        if (Application.isPlaying)
            Destroy(generatedMesh);
        else
            DestroyImmediate(generatedMesh);

        generatedMesh = null;
    }

    private void OnDestroy() {
        ReleaseMesh();
    }

    private void OnDrawGizmosSelected() {
        if (Density == null)
            return;

        Matrix4x4 previousMatrix =
            Gizmos.matrix;

        Color previousColor =
            Gizmos.color;

        Gizmos.matrix =
            transform.localToWorldMatrix;

        Gizmos.color =
            Color.yellow;

        float size =
            Density.CellsPerAxis *
            SampleSpacing;

        Gizmos.DrawWireCube(
            Vector3.one * (size * 0.5f),
            Vector3.one * size);

        Gizmos.matrix =
            previousMatrix;

        Gizmos.color =
            previousColor;
    }
}