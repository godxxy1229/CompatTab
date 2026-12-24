using System.Drawing;
using System.IO;

namespace CompatTab
{
    // Windows Forms ignores the icon of the EXE file, so each window has to set its own.
    internal static class AppIcon
    {
        // Holds every size, so the title bar and the taskbar each get a sharp one.
        // Null in test builds without the resource, which leaves the Windows Forms default.
        internal static readonly Icon Shared=Load();

        static Icon Load()
        {
            using (Stream file=typeof(AppIcon).Assembly.GetManifestResourceStream("CompatTab.ico"))
                return file==null ? null : new Icon(file);
        }
    }
}
