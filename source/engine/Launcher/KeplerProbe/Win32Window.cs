using System.ComponentModel;
using System.Runtime.InteropServices;

// No SDL, WinForms, native plugin, or game process dependency.
internal sealed class Win32Window : IDisposable
{
    private const uint OverlappedWindow=0x00CF0000, Visible=0x10000000, Popup=0x80000000;
    private const uint WmClose=0x0010, WmDestroy=0x0002, WmKeyDown=0x0100, WmQuit=0x0012;
    private readonly string className="SboxKeplerAlpha5_"+Guid.NewGuid().ToString("N");
    private readonly WindowProc callback;
    private readonly Queue<int> keys=new();
    private bool registered, fullscreen;
    private Rect saved;
    internal nint Handle { get; private set; }
    internal nint Instance { get; }
    internal bool Closed { get; private set; }

    internal Win32Window(int width,int height)
    {
        if (!OperatingSystem.IsWindows() || !Environment.Is64BitProcess)
            throw new PlatformNotSupportedException("Alpha 5 requires Windows x64");
        SetProcessDPIAware();
        Instance=GetModuleHandleW(null);
        callback=OnMessage;
        var wc=new WndClass {
            Size=(uint)Marshal.SizeOf<WndClass>(), Instance=Instance, Proc=callback,
            Cursor=LoadCursorW(0,(nint)32512), ClassName=className
        };
        if (RegisterClassExW(ref wc)==0) throw Error("RegisterClassExW");
        registered=true;
        try
        {
            width=Math.Clamp(width,320,Math.Max(320,GetSystemMetrics(0)-80));
            height=Math.Clamp(height,240,Math.Max(240,GetSystemMetrics(1)-120));
            var rect=new Rect { Right=width, Bottom=height };
            if (!AdjustWindowRectEx(ref rect,OverlappedWindow,false,0)) throw Error("AdjustWindowRectEx");
            Handle=CreateWindowExW(0,className,"s&box Kepler Alpha 5 - starting",
                OverlappedWindow|Visible, (GetSystemMetrics(0)-(rect.Right-rect.Left))/2,
                (GetSystemMetrics(1)-(rect.Bottom-rect.Top))/2, rect.Right-rect.Left,rect.Bottom-rect.Top,
                0,0,Instance,0);
            if(Handle==0) throw Error("CreateWindowExW");
            ShowWindow(Handle,5);
        }
        catch { Dispose(); throw; }
    }
    internal (int Width,int Height) ClientSize
    {
        get
        {
            if(Handle==0 || IsIconic(Handle)) return (0,0);
            if(!GetClientRect(Handle,out var r)) throw Error("GetClientRect");
            return (Math.Max(0,r.Right-r.Left),Math.Max(0,r.Bottom-r.Top));
        }
    }
    internal void Pump()
    {
        while(PeekMessageW(out var msg,0,0,0,1))
        {
            if(msg.Id==WmQuit) { Closed=true; continue; }
            TranslateMessage(ref msg); DispatchMessageW(ref msg);
        }
    }
    internal bool TryKey(out int key)=>keys.TryDequeue(out key);
    internal bool Down(int key)=>GetForegroundWindow()==Handle && (GetAsyncKeyState(key)&0x8000)!=0;
    internal void Title(string title)=>SetWindowTextW(Handle,title);
    internal void RequestClose()=>Closed=true;

    internal void ToggleFullscreen()
    {
        const uint flags=0x0020|0x0004|0x0010; // FRAMECHANGED, NOZORDER, NOACTIVATE
        if(!fullscreen)
        {
            if(!GetWindowRect(Handle,out saved)) throw Error("GetWindowRect");
            var monitor=new MonitorInfo { Size=(uint)Marshal.SizeOf<MonitorInfo>() };
            if(!GetMonitorInfoW(MonitorFromWindow(Handle,2),ref monitor)) throw Error("GetMonitorInfoW");
            SetWindowLongPtrW(Handle,-16,(nint)(long)(Popup|Visible));
            var r=monitor.Monitor;
            if(!SetWindowPos(Handle,0,r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top,flags)) throw Error("SetWindowPos");
        }
        else
        {
            SetWindowLongPtrW(Handle,-16,(nint)(long)(OverlappedWindow|Visible));
            if(!SetWindowPos(Handle,0,saved.Left,saved.Top,saved.Right-saved.Left,saved.Bottom-saved.Top,flags))
                throw Error("SetWindowPos restore");
        }
        fullscreen=!fullscreen;
    }
    private nint OnMessage(nint hwnd,uint msg,nuint wParam,nint lParam)
    {
        if(msg==WmClose || msg==WmDestroy) { Closed=true; return 0; }
        if(msg==WmKeyDown && ((long)lParam & (1L<<30))==0) keys.Enqueue((int)wParam);
        return DefWindowProcW(hwnd,msg,wParam,lParam);
    }
    public void Dispose()
    {
        if(Handle!=0) { DestroyWindow(Handle); Handle=0; }
        if(registered) { UnregisterClassW(className,Instance); registered=false; }
        GC.KeepAlive(callback);
    }
    static Win32Exception Error(string name)=>new(Marshal.GetLastWin32Error(),name);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint WindowProc(nint hwnd,uint msg,nuint wParam,nint lParam);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct WndClass
    {
        public uint Size,Style;
        [MarshalAs(UnmanagedType.FunctionPtr)] public WindowProc Proc;
        public int ClassExtra,WindowExtra;
        public nint Instance,Icon,Cursor,Background;
        [MarshalAs(UnmanagedType.LPWStr)] public string MenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string ClassName;
        public nint IconSmall;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Point {public int X,Y;}
    [StructLayout(LayoutKind.Sequential)] private struct Message {public nint Hwnd; public uint Id; public nuint WParam; public nint LParam; public uint Time; public Point Pt; public uint Private;}
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInfo {public uint Size; public Rect Monitor,Work; public uint Flags;}
    [DllImport("kernel32.dll",ExactSpelling=true,CharSet=CharSet.Unicode,SetLastError=true)] static extern nint GetModuleHandleW(string name);
    [DllImport("user32.dll",ExactSpelling=true,CharSet=CharSet.Unicode,SetLastError=true)] static extern ushort RegisterClassExW(ref WndClass wc);
    [DllImport("user32.dll",ExactSpelling=true,CharSet=CharSet.Unicode)] static extern bool UnregisterClassW(string cls,nint inst);
    [DllImport("user32.dll",ExactSpelling=true,CharSet=CharSet.Unicode,SetLastError=true)] static extern nint CreateWindowExW(uint ex,string cls,string title,uint style,int x,int y,int w,int h,nint parent,nint menu,nint inst,nint param);
    [DllImport("user32.dll",ExactSpelling=true)] static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32.dll",ExactSpelling=true)] static extern bool ShowWindow(nint hwnd,int command);
    [DllImport("user32.dll",ExactSpelling=true)] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll",ExactSpelling=true)] static extern nint LoadCursorW(nint inst,nint cursor);
    [DllImport("user32.dll",ExactSpelling=true)] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll",ExactSpelling=true,SetLastError=true)] static extern bool AdjustWindowRectEx(ref Rect r,uint style,bool menu,uint ex);
    [DllImport("user32.dll",ExactSpelling=true,SetLastError=true)] static extern bool GetClientRect(nint hwnd,out Rect r);
    [DllImport("user32.dll",ExactSpelling=true,SetLastError=true)] static extern bool GetWindowRect(nint hwnd,out Rect r);
    [DllImport("user32.dll",ExactSpelling=true)] static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll",ExactSpelling=true)] static extern bool PeekMessageW(out Message msg,nint hwnd,uint min,uint max,uint remove);
    [DllImport("user32.dll",ExactSpelling=true)] static extern bool TranslateMessage(ref Message msg);
    [DllImport("user32.dll",ExactSpelling=true)] static extern nint DispatchMessageW(ref Message msg);
    [DllImport("user32.dll",ExactSpelling=true)] static extern nint DefWindowProcW(nint hwnd,uint msg,nuint wp,nint lp);
    [DllImport("user32.dll",ExactSpelling=true)] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll",ExactSpelling=true)] static extern nint GetForegroundWindow();
    [DllImport("user32.dll",ExactSpelling=true,CharSet=CharSet.Unicode)] static extern bool SetWindowTextW(nint hwnd,string text);
    [DllImport("user32.dll",ExactSpelling=true)] static extern nint MonitorFromWindow(nint hwnd,uint flags);
    [DllImport("user32.dll",ExactSpelling=true,SetLastError=true)] static extern bool GetMonitorInfoW(nint monitor,ref MonitorInfo info);
    [DllImport("user32.dll",ExactSpelling=true,SetLastError=true)] static extern nint SetWindowLongPtrW(nint hwnd,int index,nint value);
    [DllImport("user32.dll",ExactSpelling=true,SetLastError=true)] static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int w,int h,uint flags);
}
