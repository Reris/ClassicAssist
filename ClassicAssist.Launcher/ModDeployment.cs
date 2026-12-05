#region License

// Copyright (C) 2026 Reetus
// 
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
// 
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

#endregion

using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace ClassicAssist.Launcher
{
    /// <summary>
    ///     ClassicUO 2.0 no longer takes a <c>-plugins</c> command line argument. .NET plugins are
    ///     hosted by the <c>legacy-plugins</c> WASM mod, which reads its plugin list from
    ///     <c>Data/Mods/legacy-plugins/storage.json</c> with paths relative to <c>Data/Plugins</c>.
    /// </summary>
    public static class ModDeployment
    {
        public const string LEGACY_PLUGINS_MOD_NAME = "legacy-plugins";
        public const string CLASSICASSIST_PLUGIN_NAME = "ClassicAssist";
        public const string CLASSICASSIST_ASSEMBLY_NAME = "ClassicAssist.dll";
        public const string MOD_MANIFEST_FILENAME = "mod.json";
        public const string MOD_WASM_FILENAME = "mod.wasm";
        public const string STORAGE_FILENAME = "storage.json";
        public const string VERSION_MARKER_FILENAME = ".classicassist-version";

        public static string GetModsDirectory( string clientDirectory )
        {
            return Path.Combine( clientDirectory, "Data", "Mods" );
        }

        public static string GetPluginsDirectory( string clientDirectory )
        {
            return Path.Combine( clientDirectory, "Data", "Plugins" );
        }

        public static string GetLegacyPluginsModDirectory( string clientDirectory )
        {
            return Path.Combine( GetModsDirectory( clientDirectory ), LEGACY_PLUGINS_MOD_NAME );
        }

        public const string PLUGIN_PROXY_MOD_NAME = "ClassicAssist.PluginProxy";
        public const string ENGINE_EXECUTABLE_NAME = "ClassicAssist.exe";
        public const string PROXY_ENDPOINT_FILENAME = "proxy.url";

        public static string GetPluginProxyModDirectory( string clientDirectory )
        {
            return Path.Combine( GetModsDirectory( clientDirectory ), PLUGIN_PROXY_MOD_NAME );
        }

        /// <summary>Where the build puts the PluginProxy mod (mod.wasm + mod.json), next to the launcher.</summary>
        public static string GetPluginProxySourceDirectory( string launcherDirectory )
        {
            return Path.Combine( launcherDirectory, "Mods", PLUGIN_PROXY_MOD_NAME );
        }

        /// <summary>
        ///     Copies the PluginProxy mod into the client's <c>Data/Mods</c>. False when the source has no mod.wasm.
        /// </summary>
        public static bool DeployPluginProxy( string clientDirectory, string sourceDirectory )
        {
            if ( !File.Exists( Path.Combine( sourceDirectory, MOD_WASM_FILENAME ) ) || !File.Exists( Path.Combine( sourceDirectory, MOD_MANIFEST_FILENAME ) ) )
            {
                return false;
            }

            CopyDirectory( sourceDirectory, GetPluginProxyModDirectory( clientDirectory ) );

            return true;
        }

        /// <summary>
        ///     The mod reads the engine's WebSocket address from <c>proxy.url</c> in its own folder, the only place a mod can read from.
        /// </summary>
        public static void WriteProxyEndpoint( string clientDirectory, int port )
        {
            Directory.CreateDirectory( GetPluginProxyModDirectory( clientDirectory ) );

            File.WriteAllText( Path.Combine( GetPluginProxyModDirectory( clientDirectory ), PROXY_ENDPOINT_FILENAME ), $"ws://127.0.0.1:{port}/" );
        }

        public static int FindFreePort()
        {
            System.Net.Sockets.TcpListener listener = new System.Net.Sockets.TcpListener( System.Net.IPAddress.Loopback, 0 );

            listener.Start();

            try
            {
                return ( (System.Net.IPEndPoint) listener.LocalEndpoint ).Port;
            }
            finally
            {
                listener.Stop();
            }
        }
        public static string GetStoragePath( string clientDirectory )
        {
            return Path.Combine( GetLegacyPluginsModDirectory( clientDirectory ), STORAGE_FILENAME );
        }

        public static string GetClassicAssistPluginDirectory( string clientDirectory )
        {
            return Path.Combine( GetPluginsDirectory( clientDirectory ), CLASSICASSIST_PLUGIN_NAME );
        }

        public static bool IsLegacyPluginsModInstalled( string clientDirectory )
        {
            string directory = GetLegacyPluginsModDirectory( clientDirectory );

            return File.Exists( Path.Combine( directory, MOD_MANIFEST_FILENAME ) ) &&
                   File.Exists( Path.Combine( directory, MOD_WASM_FILENAME ) );
        }

        /// <summary>
        ///     The mod resolves plugin paths against <c>Data/Plugins</c>, so anything below that
        ///     directory is stored relative to it. Paths outside it are stored absolute, which both
        ///     <see cref="Path.Combine(string,string)"/> and Rust's <c>PathBuf::join</c> treat as a
        ///     replacement of the base path.
        /// </summary>
        public static string ToPluginPath( string clientDirectory, string pluginPath )
        {
            string pluginsDirectory = Path.GetFullPath( GetPluginsDirectory( clientDirectory ) );
            string fullPath = Path.GetFullPath( pluginPath );

            string relative = Path.GetRelativePath( pluginsDirectory, fullPath );

            if ( relative == ".." || relative.StartsWith( $"..{Path.DirectorySeparatorChar}" ) || Path.IsPathRooted( relative ) )
            {
                return fullPath;
            }

            return relative.Replace( Path.DirectorySeparatorChar, '/' );
        }

        public static IReadOnlyList<string> BuildPluginList( string clientDirectory, IEnumerable<string> additionalPlugins )
        {
            List<string> plugins = new List<string> { $"{CLASSICASSIST_PLUGIN_NAME}/{CLASSICASSIST_ASSEMBLY_NAME}" };

            if ( additionalPlugins == null )
            {
                return plugins;
            }

            foreach ( string plugin in additionalPlugins )
            {
                if ( string.IsNullOrWhiteSpace( plugin ) )
                {
                    continue;
                }

                string path = ToPluginPath( clientDirectory, plugin );

                if ( !plugins.Contains( path, StringComparer.OrdinalIgnoreCase ) )
                {
                    plugins.Add( path );
                }
            }

            return plugins;
        }

        public static void WritePluginList( string clientDirectory, IEnumerable<string> additionalPlugins )
        {
            Directory.CreateDirectory( GetLegacyPluginsModDirectory( clientDirectory ) );

            JObject storage = new JObject { { "plugins", new JArray( BuildPluginList( clientDirectory, additionalPlugins ) ) } };

            File.WriteAllText( GetStoragePath( clientDirectory ), storage.ToString() );
        }

        /// <summary>
        ///     Copies the ClassicAssist runtime next to the client so the mod can load it. Files that
        ///     are already up to date are left alone, and a version marker skips the walk entirely
        ///     when nothing changed.
        /// </summary>
        public static void DeployClassicAssist( string clientDirectory, string sourceDirectory )
        {
            string target = GetClassicAssistPluginDirectory( clientDirectory );
            string marker = Path.Combine( target, VERSION_MARKER_FILENAME );
            string version = GetSourceVersion( sourceDirectory );

            if ( File.Exists( marker ) && File.ReadAllText( marker ).Trim() == version )
            {
                return;
            }

            CopyDirectory( sourceDirectory, target );

            File.WriteAllText( marker, version );
        }

        public static async Task<bool> EnsureLegacyPluginsModAsync( string clientDirectory )
        {
            if ( IsLegacyPluginsModInstalled( clientDirectory ) )
            {
                return true;
            }

            try
            {
                return await DownloadLegacyPluginsModAsync( clientDirectory );
            }
            catch ( Exception )
            {
                // A failed download just means the mod is not installed, the caller reports it.
                return false;
            }
        }

        private static async Task<bool> DownloadLegacyPluginsModAsync( string clientDirectory )
        {
            string registryUrl = ConfigurationManager.AppSettings["MODS_REGISTRY_URL"];

            if ( string.IsNullOrEmpty( registryUrl ) )
            {
                return false;
            }

            using HttpClient client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd( "ClassicAssist.Launcher" );

            JObject registry = JObject.Parse( await client.GetStringAsync( registryUrl ) );

            JToken entry = registry["mods"]?.FirstOrDefault( m => m["name"]?.ToObject<string>() == LEGACY_PLUGINS_MOD_NAME );

            string download = entry?["download"]?.ToObject<string>();
            string sha256 = entry?["sha256"]?.ToObject<string>();

            if ( string.IsNullOrEmpty( download ) )
            {
                return false;
            }

            byte[] archive = await client.GetByteArrayAsync( download );

            if ( !string.IsNullOrEmpty( sha256 ) && !string.Equals( ComputeSha256( archive ), sha256, StringComparison.OrdinalIgnoreCase ) )
            {
                return false;
            }

            string temporary = Path.Combine( Path.GetTempPath(), Path.GetRandomFileName() );

            try
            {
                Directory.CreateDirectory( temporary );

                string archivePath = Path.Combine( temporary, "mod.zip" );
                File.WriteAllBytes( archivePath, archive );

                string extracted = Path.Combine( temporary, "extracted" );
                ZipFile.ExtractToDirectory( archivePath, extracted );

                string source = FindModDirectory( extracted );

                if ( source == null )
                {
                    return false;
                }

                CopyDirectory( source, GetLegacyPluginsModDirectory( clientDirectory ) );

                return true;
            }
            finally
            {
                try
                {
                    Directory.Delete( temporary, true );
                }
                catch ( IOException )
                {
                    // A leftover temp directory is not worth failing the launch over.
                }
                catch ( UnauthorizedAccessException )
                {
                }
            }
        }

        private static string GetSourceVersion( string sourceDirectory )
        {
            FileInfo assembly = new FileInfo( Path.Combine( sourceDirectory, CLASSICASSIST_ASSEMBLY_NAME ) );

            return assembly.Exists ? $"{assembly.Length}-{assembly.LastWriteTimeUtc.Ticks}" : string.Empty;
        }

        private static string FindModDirectory( string root )
        {
            if ( File.Exists( Path.Combine( root, MOD_WASM_FILENAME ) ) )
            {
                return root;
            }

            foreach ( string directory in Directory.GetDirectories( root ) )
            {
                string match = FindModDirectory( directory );

                if ( match != null )
                {
                    return match;
                }
            }

            return null;
        }

        private static string ComputeSha256( byte[] data )
        {
            using SHA256 sha256 = SHA256.Create();

            return Convert.ToHexString( sha256.ComputeHash( data ) ).ToLowerInvariant();
        }

        private static void CopyDirectory( string source, string target )
        {
            Directory.CreateDirectory( target );

            foreach ( string file in Directory.GetFiles( source ) )
            {
                string destination = Path.Combine( target, Path.GetFileName( file ) );

                FileInfo sourceInfo = new FileInfo( file );
                FileInfo destinationInfo = new FileInfo( destination );

                if ( destinationInfo.Exists && destinationInfo.Length == sourceInfo.Length &&
                     destinationInfo.LastWriteTimeUtc >= sourceInfo.LastWriteTimeUtc )
                {
                    continue;
                }

                File.Copy( file, destination, true );
            }

            foreach ( string directory in Directory.GetDirectories( source ) )
            {
                CopyDirectory( directory, Path.Combine( target, Path.GetFileName( directory ) ) );
            }
        }
    }
}
