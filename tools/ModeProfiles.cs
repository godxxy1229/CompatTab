// Shared between the installer and viewer via the generated ReleaseInfo.cs.
namespace CompatTab
{
    internal static class ModeProfiles
    {
        public static readonly int[] Modes = { 7, 8, 9, 10, 11 };

        public static int Emulation(int mode)
        {
            switch (mode)
            {
                case 7: return 7000;
                case 8: return 8888;
                case 9: return 9999;
                case 10: return 10001;
                case 11: return 11001;
                default: throw new System.ArgumentOutOfRangeException("mode");
            }
        }

        public static string FileName(int mode)
        {
            return "CompatTabIE" + mode.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".exe";
        }

        public static string HostName(int mode)
        {
            return ReleaseInfo.Host + ".ie" + mode.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
