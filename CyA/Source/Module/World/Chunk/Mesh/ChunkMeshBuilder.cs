using CyA.Source.Module.World.Chunk.Neighbor;
using System.Runtime.InteropServices;

namespace CyA.Source.Module.World.Chunk.Mesh
{
    /// <summary>
    ///     Generates a visible-face mesh from a chunk's block data.
    ///     Only faces adjacent to non-opaque (air) positions are emitted.
    ///     Chunk boundaries are resolved via <see cref="ChunkNeighborContext"/>;
    ///     missing neighbours are treated as air.
    /// </summary>
    /// <remarks>
    ///     <para>Vertex layout per vertex (stride 32 bytes):</para>
    ///     <list type="table">
    ///         <item><term>POSITION</term><description>3 × Float32 at offset 0 (location 0)</description></item>
    ///         <item><term>NORMAL</term><description>3 × Float32 at offset 12 (location 1)</description></item>
    ///         <item><term>UV</term><description>2 × Float32 at offset 24 (location 2)</description></item>
    ///     </list>
    ///     <para>Indices are 32-bit unsigned integers (uint), 6 per face (two triangles).</para>
    ///     <para>
    ///         Triangle winding and UV orientation match the existing cube shader convention
    ///         so that the same shader and material can be reused for chunk rendering.
    ///     </para>
    /// </remarks>
    internal static class ChunkMeshBuilder
    {
        // Theoretical maximum visible faces for a fully solid, fully exposed 16×16×16 chunk.
        // Used only for List pre-allocation; actual count is always ≤ this.
        private const int MaxOuterFaces = Chunk.Size * Chunk.Size * 6; // 1,536

        /// <summary>
        ///     Builds vertex and index byte buffers for all visible block faces in
        ///     <paramref name="chunk"/>, culling faces shared with adjacent opaque blocks.
        /// </summary>
        /// <param name="chunk">Source chunk whose blocks are meshed.</param>
        /// <param name="neighbors">
        ///     References to the six adjacent chunks used for boundary face culling.
        ///     Null entries are treated as fully transparent (air).
        /// </param>
        /// <returns>
        ///     A tuple of raw byte buffers ready for <c>IMesh.Create()</c>.
        ///     Both buffers are newly allocated; the caller owns their lifetime.
        /// </returns>
        public static (ReadOnlyMemory<byte> vertices, ReadOnlyMemory<byte> indices) Build(
            Chunk chunk,
            ChunkNeighborContext neighbors)
        {
            ArgumentNullException.ThrowIfNull(chunk);

            var verts = new List<float>(MaxOuterFaces * 4 * 8); // 4 vertices × 8 floats per face
            var idxs  = new List<uint>(MaxOuterFaces * 6);      // 6 indices per face

            int  size       = Chunk.Size;
            uint vertexBase = 0;

            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                if (!IsOpaque(chunk.GetBlock(x, y, z)))
                    continue;

                float x0 = x,       x1 = x + 1f;
                float y0 = y,       y1 = y + 1f;
                float z0 = z,       z1 = z + 1f;

                // ── Front (+Z) ──────────────────────────────────────────────────
                if (!IsAdjacentOpaque(chunk, neighbors, x, y, z + 1))
                {
                    AddVertex(verts, x0, y0, z1,  0f,  0f,  1f, 0f, 1f);
                    AddVertex(verts, x1, y0, z1,  0f,  0f,  1f, 1f, 1f);
                    AddVertex(verts, x1, y1, z1,  0f,  0f,  1f, 1f, 0f);
                    AddVertex(verts, x0, y1, z1,  0f,  0f,  1f, 0f, 0f);
                    AddIndices(idxs, vertexBase);
                    vertexBase += 4;
                }

                // ── Back (-Z) ───────────────────────────────────────────────────
                if (!IsAdjacentOpaque(chunk, neighbors, x, y, z - 1))
                {
                    AddVertex(verts, x0, y0, z0,  0f,  0f, -1f, 1f, 1f);
                    AddVertex(verts, x0, y1, z0,  0f,  0f, -1f, 1f, 0f);
                    AddVertex(verts, x1, y1, z0,  0f,  0f, -1f, 0f, 0f);
                    AddVertex(verts, x1, y0, z0,  0f,  0f, -1f, 0f, 1f);
                    AddIndices(idxs, vertexBase);
                    vertexBase += 4;
                }

                // ── Left (-X) ───────────────────────────────────────────────────
                if (!IsAdjacentOpaque(chunk, neighbors, x - 1, y, z))
                {
                    AddVertex(verts, x0, y0, z1, -1f,  0f,  0f, 1f, 1f);
                    AddVertex(verts, x0, y1, z1, -1f,  0f,  0f, 1f, 0f);
                    AddVertex(verts, x0, y1, z0, -1f,  0f,  0f, 0f, 0f);
                    AddVertex(verts, x0, y0, z0, -1f,  0f,  0f, 0f, 1f);
                    AddIndices(idxs, vertexBase);
                    vertexBase += 4;
                }

                // ── Right (+X) ──────────────────────────────────────────────────
                if (!IsAdjacentOpaque(chunk, neighbors, x + 1, y, z))
                {
                    AddVertex(verts, x1, y0, z0,  1f,  0f,  0f, 1f, 1f);
                    AddVertex(verts, x1, y1, z0,  1f,  0f,  0f, 1f, 0f);
                    AddVertex(verts, x1, y1, z1,  1f,  0f,  0f, 0f, 0f);
                    AddVertex(verts, x1, y0, z1,  1f,  0f,  0f, 0f, 1f);
                    AddIndices(idxs, vertexBase);
                    vertexBase += 4;
                }

                // ── Top (+Y) ────────────────────────────────────────────────────
                if (!IsAdjacentOpaque(chunk, neighbors, x, y + 1, z))
                {
                    AddVertex(verts, x0, y1, z0,  0f,  1f,  0f, 0f, 0f);
                    AddVertex(verts, x0, y1, z1,  0f,  1f,  0f, 0f, 1f);
                    AddVertex(verts, x1, y1, z1,  0f,  1f,  0f, 1f, 1f);
                    AddVertex(verts, x1, y1, z0,  0f,  1f,  0f, 1f, 0f);
                    AddIndices(idxs, vertexBase);
                    vertexBase += 4;
                }

                // ── Bottom (-Y) ─────────────────────────────────────────────────
                if (!IsAdjacentOpaque(chunk, neighbors, x, y - 1, z))
                {
                    AddVertex(verts, x0, y0, z1,  0f, -1f,  0f, 0f, 1f);
                    AddVertex(verts, x0, y0, z0,  0f, -1f,  0f, 0f, 0f);
                    AddVertex(verts, x1, y0, z0,  0f, -1f,  0f, 1f, 0f);
                    AddVertex(verts, x1, y0, z1,  0f, -1f,  0f, 1f, 1f);
                    AddIndices(idxs, vertexBase);
                    vertexBase += 4;
                }
            }

            float[] vertArray = verts.ToArray();
            uint[]  idxArray  = idxs.ToArray();

            return (
                MemoryMarshal.AsBytes(vertArray.AsSpan()).ToArray(),
                MemoryMarshal.AsBytes(idxArray.AsSpan()).ToArray()
            );
        }

        // ────────────────────────────────────────────────────────────────────────────
        // Block visibility predicate
        //
        // Isolated in a single method so that the future block-property or
        // block-render-type system can replace this decision without touching
        // the mesh generation loop.
        // ────────────────────────────────────────────────────────────────────────────

        /// <summary>Returns true for every block ID that contributes opaque geometry.</summary>
        private static bool IsOpaque(ushort blockId) => blockId != 0;

        /// <summary>
        ///     Returns true if the block at neighbour position <paramref name="nx"/>,
        ///     <paramref name="ny"/>, <paramref name="nz"/> is opaque, consulting
        ///     <paramref name="neighbors"/> when the position is outside chunk bounds.
        /// </summary>
        private static bool IsAdjacentOpaque(
            Chunk chunk, ChunkNeighborContext neighbors, int nx, int ny, int nz)
        {
            return chunk.IsInBounds(nx, ny, nz)
                ? IsOpaque(chunk.GetBlock(nx, ny, nz))
                : IsOpaque(neighbors.GetBorderBlock(nx, ny, nz));
        }

        // ────────────────────────────────────────────────────────────────────────────
        // Emission helpers
        // ────────────────────────────────────────────────────────────────────────────

        private static void AddVertex(
            List<float> verts,
            float px, float py, float pz,
            float nx, float ny, float nz,
            float u,  float texV)
        {
            verts.Add(px); verts.Add(py); verts.Add(pz);
            verts.Add(nx); verts.Add(ny); verts.Add(nz);
            verts.Add(u);  verts.Add(texV);
        }

        private static void AddIndices(List<uint> idxs, uint b)
        {
            idxs.Add(b);     idxs.Add(b + 1); idxs.Add(b + 2);
            idxs.Add(b + 2); idxs.Add(b + 3); idxs.Add(b);
        }
    }
}
