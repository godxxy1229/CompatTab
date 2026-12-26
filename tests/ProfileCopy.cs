// Compile with Profiles.cs, Strings.cs, Protocol.cs, Target.cs and ReleaseInfo.cs.
// No registry, installed profiles or child processes are needed.
using System;
using System.IO;

namespace CompatTab
{
    internal static class ProfileCopyCheck
    {
        // A successful read can return less than requested. Simulate early EOF
        // separately from a length mismatch, including when both streams end early.
        sealed class ShortReads : MemoryStream
        {
            readonly int chunk, end;

            internal ShortReads(byte[] data, int chunk, int end) : base(data, false)
            {
                this.chunk = chunk;
                this.end = end;
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                int available = end - (int)Position;
                return base.Read(buffer, offset, Math.Min(available, Math.Min(chunk, count)));
            }
        }

        static void Check(byte[] original, byte[] copy, bool expected, string label,
            int sourceEnd = Int32.MaxValue, int copyEnd = Int32.MaxValue)
        {
            bool accepted = true;
            using (var a = new ShortReads(original, 113, sourceEnd))
            using (var b = new ShortReads(copy, 37, copyEnd))
            {
                try { Profiles.VerifyCopy(a, b); }
                catch (InvalidDataException) { accepted = false; }
            }
            if (accepted != expected) throw new Exception(label);
        }

        static int Main()
        {
            try
            {
                const int block = 16 * 1024;
                byte[] image = new byte[2 * block + 19];
                for (int i = 0; i < image.Length; ++i) image[i] = (byte)(i % 251);
                byte[] copy = (byte[])image.Clone();
                Check(image, copy, true, "equal with short reads");
                Check(new byte[block], new byte[block], true, "full block");
                foreach (int index in new[] { 0, block - 1, block, 2 * block, image.Length - 1 })
                {
                    copy[index] ^= 1;
                    Check(image, copy, false, "different byte " + index);
                    copy[index] ^= 1;
                }
                Check(image, copy, false, "source EOF", block);
                Check(image, copy, false, "copy EOF", copyEnd: image.Length - 1);
                Check(image, copy, false, "both EOF", block + 1, block + 1);
                Array.Resize(ref copy, image.Length - 1);
                Check(image, copy, false, "shorter copy");
                Check(copy, image, false, "longer copy");
                Console.WriteLine("PASS exact profile copy, block boundaries, short reads, early EOF and lengths");
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
    }
}
