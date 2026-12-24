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
        [DispId(250)]
        void BeforeNavigate2([MarshalAs(UnmanagedType.IDispatch)] object source, ref object url,
            ref object flags, ref object frame, ref object post, ref object headers,
            [In,Out,MarshalAs(UnmanagedType.VariantBool)] ref bool cancel);
        [DispId(252)]
        void NavigateComplete2([MarshalAs(UnmanagedType.IDispatch)] object source, ref object url);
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
        readonly LegacyBrowser browser;
        IConnectionPoint point;
        int cookie;

        internal PopupHandler(LegacyBrowser browser)
        {
            this.browser = browser;
            var container = browser.ActiveXInstance as IConnectionPointContainer;
            if (container==null) throw new InvalidCastException();
            Guid id = typeof(IPopupEvents).GUID;
            container.FindConnectionPoint(ref id, out point);
            point.Advise(this,out cookie);
        }

        public void BeforeNavigate2(object source, ref object url, ref object flags, ref object frame,
            ref object post, ref object headers, ref bool cancel)
        {
            // Do not copy or replay form data. Consent is synchronous and applies
            // to this original navigation only. Leave any earlier veto in place.
            if (cancel) return;
            cancel=true;
            try
            {
                if (browser.Before!=null)
                    cancel=!browser.Before(url as string,Object.ReferenceEquals(source,browser.ActiveXInstance));
            }
            catch { cancel=true; }
        }

        public void NavigateComplete2(object source, ref object url)
        {
            if (browser.Completed==null || browser.IsDisposed) return;
            try { browser.Completed(url as string,Object.ReferenceEquals(source,browser.ActiveXInstance)); }
            catch
            {
                if (browser.IsDisposed) return;
                browser.Covered=true;
                browser.Recovering=false;
                browser.Visible=false;
                try { browser.Stop(); } catch (COMException) { }
            }
        }

        public void WindowClosing(bool isChild,ref bool cancel)
        {
            // A page can close a popup it opened, never the main viewer.
            cancel = true;
            if (browser.PageClosed!=null) try { browser.PageClosed(); } catch (InvalidOperationException) { }
        }

        public void NewWindow3(ref object dispatch,ref bool cancel,int flags,string context,string url)
        {
            if (cancel) return;
            cancel = true;
            try
            {
                if (browser.OpenPopup==null) return;
                object child = browser.OpenPopup(context,url);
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
