// NewWindow3 interop adapted from XXXOneChen/ie-helper. MIT, see LICENSE.
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Windows.Forms;

namespace CompatTab
{
    [ComVisible(true),Guid("34A715A0-6587-11D0-924A-0020AFC7AC4D"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IPopupEvents
    {
        [DispId(263)]
        void WindowClosing(bool isChild,[In,Out] ref bool cancel);
        [DispId(273)]
        void NewWindow3([In,Out,MarshalAs(UnmanagedType.IDispatch)] ref object dispatch,
            [In,Out] ref bool cancel, int flags, [MarshalAs(UnmanagedType.BStr)] string context,
            [MarshalAs(UnmanagedType.BStr)] string url);
    }

    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class PopupHandler : StandardOleMarshalObject, IPopupEvents, IDisposable
    {
        readonly Func<string,object> open;
        readonly Action close;
        IConnectionPoint point;
        int cookie;

        internal PopupHandler(WebBrowser browser, Func<string,object> open, Action close = null)
        {
            this.open = open;
            this.close = close;
            var container = browser.ActiveXInstance as IConnectionPointContainer;
            if (container==null) throw new InvalidCastException();
            Guid id = typeof(IPopupEvents).GUID;
            container.FindConnectionPoint(ref id, out point);
            point.Advise(this,out cookie);
        }

        public void WindowClosing(bool isChild,ref bool cancel)
        {
            // A page can close a popup it opened, never the main viewer.
            cancel = true;
            if (close!=null) try { close(); } catch (InvalidOperationException) { }
        }

        public void NewWindow3(ref object dispatch,ref bool cancel,int flags,string context,string url)
        {
            cancel = true;
            try
            {
                object child = open(url);
                if (child!=null) { dispatch = child; cancel = false; }
            }
            catch { cancel = true; }
        }

        public void Dispose()
        {
            if (point == null) return;
            IConnectionPoint current = point;
            point = null;
            // A page that closes its own window can tear the control down first.
            try { current.Unadvise(cookie); }
            catch (COMException) { }
            catch (InvalidComObjectException) { }
        }
    }
}
