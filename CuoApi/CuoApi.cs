// Replacement for cuoapi.dll: the ClassicUO plugin API (PluginHeader + delegates), declared in source so it can be
// linked into every project (ClassicAssist, ClassicAssist.Proxy, ClassicAssist.Tests) and extended with the newer members.
//
// PluginHeader mirrors ClassicUO's own PluginHeader (Sequential, pointer-sized slots after ClientVersion). The order is
// ABI: do not reorder, only append.
//
// Packet callbacks use the *_new slots: the legacy OnRecv/OnSend/Recv/Send are declared in ClassicUO as
// `bool(ref byte[] data, ref int length)`, which has no size information and cannot be marshaled between runtimes
// (the receiving side only gets a 1-element array). The *_new slots pass a plain pointer plus an explicit length.

using System;
using System.Runtime.InteropServices;

namespace CUO_API
{
    [StructLayout( LayoutKind.Sequential )]
    public struct ArtInfo
    {
        public long Address;
        public long Size;
        public long CompressedSize;
    }

    [StructLayout( LayoutKind.Sequential )]
    public struct PluginHeader
    {
        public int ClientVersion;
        public IntPtr HWND;
        public IntPtr OnRecv; // legacy, unused
        public IntPtr OnSend; // legacy, unused
        public IntPtr OnHotkeyPressed;
        public IntPtr OnMouse;
        public IntPtr OnPlayerPositionChanged;
        public IntPtr OnClientClosing;
        public IntPtr OnInitialize;
        public IntPtr OnConnected;
        public IntPtr OnDisconnected;
        public IntPtr OnFocusGained;
        public IntPtr OnFocusLost;
        public IntPtr GetUOFilePath;
        public IntPtr Recv; // legacy, unused
        public IntPtr Send; // legacy, unused
        public IntPtr GetPacketLength;
        public IntPtr GetPlayerPosition;
        public IntPtr CastSpell;
        public IntPtr GetStaticImage;
        public IntPtr Tick;
        public IntPtr RequestMove;
        public IntPtr SetTitle;
        public IntPtr OnRecv_new;
        public IntPtr OnSend_new;
        public IntPtr Recv_new;
        public IntPtr Send_new;
        public IntPtr OnDrawCmdList;
        public IntPtr SDL_Window;
        public IntPtr OnWndProc;
        public IntPtr GetStaticData;
        public IntPtr GetTileData;
        public IntPtr GetCliloc;
    }

    /// <summary>Packet callback/sender: <paramref name="data"/> points at the packet buffer, <paramref name="length"/> is its length in bytes.</summary>
    [return: MarshalAs( UnmanagedType.I1 )]
    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate bool OnPacketSendRecv_new( IntPtr data, ref int length );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate short OnGetPacketLength( int id );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate bool OnGetPlayerPosition( out int x, out int y, out int z );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnCastSpell( int idx );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate bool OnHotkey( int key, int mod, bool pressed );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnMouse( int button, int wheel );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnUpdatePlayerPosition( int x, int y, int z );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnClientClose();

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnInitialize();

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnConnected();

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnDisconnected();

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnFocusGained();

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnFocusLost();

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnGetStaticImage( ushort g, ref ArtInfo art );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate string OnGetUOFilePath();

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnTick();

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate bool RequestMove( int dir, bool run );

    [UnmanagedFunctionPointer( CallingConvention.Cdecl )]
    public delegate void OnSetTitle( string title );
}
