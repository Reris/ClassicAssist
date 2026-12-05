using System;
using System.IO;
using Assistant;

namespace ClassicAssist;

/// <summary>
///     The ClassicAssist engine process. The ClassicAssist.PluginProxy mod, running inside ClassicUO, connects to it over a
///     loopback WebSocket (see <c>Engine.Proxy.cs</c>); the launcher starts this process before the client.
///     <para />
///     Configuration, --name:value command line argument:
///     --proxyport — port the PluginProxy mod connects to (0 = no proxy, for debugging),
///     --uopath — Ultima Online client data directory (the mod API has no way to tell us),
///     --clientversion — client version until the mod reports the real one.
/// </summary>
public static class Program
{
    private static readonly Version DEFAULT_CLIENT_VERSION = new( 7, 0, 104, 0 );

    public static void Main( string[] args )
    {
        string uoPath = GetCommandLineValue( "uopath", args );

        if ( string.IsNullOrWhiteSpace( uoPath ) || !Directory.Exists( uoPath ) )
        {
            throw new InvalidOperationException( "The Ultima Online client directory is not configured or not found. Set the --uopath:<path>." );
        }

        string port = GetCommandLineValue( "proxyport", args );

        // ReSharper disable LocalizableElement
        Console.WriteLine( "ClassicAssist engine" );
        Console.WriteLine( $"  UO client path: {uoPath}" );
        Console.WriteLine( $"  Proxy port: {( string.IsNullOrWhiteSpace( port ) ? "none" : port )}" );
        // ReSharper restore LocalizableElement

        Engine.ClientPath = uoPath;
        Engine.ClientVersion = ResolveClientVersion( args );
        Engine.ProxyPort = int.TryParse( port, out int proxyPort ) ? proxyPort : 0;

        Engine.Startup();

        Engine.ShutdownTask.Wait();
    }

    private static Version ResolveClientVersion( string[] arguments )
    {
        string value = GetCommandLineValue( "clientversion", arguments );

        if ( string.IsNullOrWhiteSpace( value ) )
        {
            return DEFAULT_CLIENT_VERSION;
        }

        if ( !Version.TryParse( value, out Version version ) )
        {
            throw new FormatException( $"Invalid client version '{value}'. Set a version like 7.0.104.0 with the --clientversion:<version> command line argument." );
        }

        return version;
    }

    private static string GetCommandLineValue( string optionName, string[] arguments )
    {
        string prefix = $"--{optionName}";

        foreach ( string argument in arguments )
        {
            if ( !argument.StartsWith( prefix, StringComparison.OrdinalIgnoreCase ) )
            {
                continue;
            }

            string remainder = argument[prefix.Length..];

            if ( remainder.Length > 1 && ( remainder[0] == ':' || remainder[0] == '=' ) )
            {
                return remainder[1..].Trim( '"' );
            }
        }

        return null;
    }
}