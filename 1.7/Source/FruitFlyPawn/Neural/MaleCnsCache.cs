using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace FruitFlyPawn.Neural
{
    public partial class ConnectomeGraph
    {
        // Independently computed from v1.0 with PyArrow. The digest covers the
        // traced ID order, row offsets, destinations and every original weight.
        private const string GraphSha256 = "11457BF98F60F74AFCF5A39370CFEA0B380CA0AC0CBB863CBCD903B47192D032";
        private static string CachePath => Path.Combine(Path.GetTempPath(), "FruitFlyPawn-MaleCNS-v1.0.csr");

        private void VerifyGraph()
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(MemoryMarshal.AsBytes(BodyIds.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(RowPointers.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(ColumnIndices.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(SynapseWeights.AsSpan()));
            if (Convert.ToHexString(hash.GetHashAndReset()) != GraphSha256)
                throw new InvalidDataException("The MaleCNS connection graph failed verification.");
        }

        private bool TryReadCache()
        {
            try
            {
                if (!File.Exists(CachePath))
                    return false;

                using var stream = File.OpenRead(CachePath);
                stream.ReadExactly(MemoryMarshal.AsBytes(RowPointers.AsSpan()));
                stream.ReadExactly(MemoryMarshal.AsBytes(ColumnIndices.AsSpan()));
                stream.ReadExactly(MemoryMarshal.AsBytes(SynapseWeights.AsSpan()));
                VerifyGraph();
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                // Rebuild from the verified Feather inputs. BuildRows fills both
                // edge arrays completely but needs zeroed row counters.
                Array.Clear(RowPointers);
                return false;
            }
        }

        private void TryWriteCache()
        {
            try
            {
                string temporary = CachePath + "." + Guid.NewGuid().ToString("N");
                try
                {
                    using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(MemoryMarshal.AsBytes(RowPointers.AsSpan()));
                        stream.Write(MemoryMarshal.AsBytes(ColumnIndices.AsSpan()));
                        stream.Write(MemoryMarshal.AsBytes(SynapseWeights.AsSpan()));
                    }
                    File.Move(temporary, CachePath, overwrite: true);
                }
                finally
                {
                    File.Delete(temporary);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A read-only or full temporary directory must not disable MaleCNS.
            }
        }
    }
}
