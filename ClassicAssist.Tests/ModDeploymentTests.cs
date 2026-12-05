#region License

// Copyright (C) 2026 Reetus
// 
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY

#endregion

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClassicAssist.Launcher;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace ClassicAssist.Tests
{
    [TestClass]
    public class ModDeploymentTests
    {
        private string _clientDirectory;
        private string _sourceDirectory;

        [TestInitialize]
        public void Initialize()
        {
            string root = Path.Combine( Path.GetTempPath(), Guid.NewGuid().ToString() );

            _clientDirectory = Path.Combine( root, "client" );
            _sourceDirectory = Path.Combine( root, "source" );

            Directory.CreateDirectory( _clientDirectory );
            Directory.CreateDirectory( _sourceDirectory );
        }

        [TestCleanup]
        public void Cleanup()
        {
            string root = Path.GetDirectoryName( _clientDirectory );

            if ( root != null && Directory.Exists( root ) )
            {
                Directory.Delete( root, true );
            }
        }

        [TestMethod]
        public void PluginPathInsidePluginsDirectoryIsRelative()
        {
            string plugin = Path.Combine( ModDeployment.GetPluginsDirectory( _clientDirectory ), "Razor", "RazorEnhanced.dll" );

            Assert.AreEqual( "Razor/RazorEnhanced.dll", ModDeployment.ToPluginPath( _clientDirectory, plugin ) );
        }

        [TestMethod]
        public void PluginPathOutsidePluginsDirectoryIsAbsolute()
        {
            string plugin = Path.Combine( _sourceDirectory, "Other.dll" );

            Assert.AreEqual( Path.GetFullPath( plugin ), ModDeployment.ToPluginPath( _clientDirectory, plugin ) );
        }

        [TestMethod]
        public void PluginListStartsWithClassicAssist()
        {
            IReadOnlyList<string> plugins = ModDeployment.BuildPluginList( _clientDirectory, null );

            Assert.AreEqual( 1, plugins.Count );
            Assert.AreEqual( "ClassicAssist/ClassicAssist.dll", plugins[0] );
        }

        [TestMethod]
        public void PluginListDeduplicatesClassicAssist()
        {
            string classicAssist = Path.Combine( ModDeployment.GetClassicAssistPluginDirectory( _clientDirectory ), "ClassicAssist.dll" );

            IReadOnlyList<string> plugins = ModDeployment.BuildPluginList( _clientDirectory, new[] { classicAssist } );

            Assert.AreEqual( 1, plugins.Count );
        }

        [TestMethod]
        public void WritePluginListWritesStorageJson()
        {
            string plugin = Path.Combine( ModDeployment.GetPluginsDirectory( _clientDirectory ), "Razor", "RazorEnhanced.dll" );

            ModDeployment.WritePluginList( _clientDirectory, new[] { plugin } );

            JObject storage = JObject.Parse( File.ReadAllText( ModDeployment.GetStoragePath( _clientDirectory ) ) );

            string[] plugins = storage["plugins"].Select( token => token.ToObject<string>() ).ToArray();

            CollectionAssert.AreEqual( new[] { "ClassicAssist/ClassicAssist.dll", "Razor/RazorEnhanced.dll" }, plugins );
        }

        [TestMethod]
        public void IsLegacyPluginsModInstalledRequiresManifestAndWasm()
        {
            string directory = ModDeployment.GetLegacyPluginsModDirectory( _clientDirectory );

            Directory.CreateDirectory( directory );

            Assert.IsFalse( ModDeployment.IsLegacyPluginsModInstalled( _clientDirectory ) );

            File.WriteAllText( Path.Combine( directory, "mod.json" ), "{}" );

            Assert.IsFalse( ModDeployment.IsLegacyPluginsModInstalled( _clientDirectory ) );

            File.WriteAllBytes( Path.Combine( directory, "mod.wasm" ), new byte[] { 0 } );

            Assert.IsTrue( ModDeployment.IsLegacyPluginsModInstalled( _clientDirectory ) );
        }

        [TestMethod]
        public async Task EnsureLegacyPluginsModAsyncReturnsTrueWhenModInstalled()
        {
            string directory = ModDeployment.GetLegacyPluginsModDirectory( _clientDirectory );

            Directory.CreateDirectory( directory );
            File.WriteAllText( Path.Combine( directory, "mod.json" ), "{}" );
            File.WriteAllBytes( Path.Combine( directory, "mod.wasm" ), new byte[] { 0 } );

            Assert.IsTrue( await ModDeployment.EnsureLegacyPluginsModAsync( _clientDirectory ) );
        }

        [TestMethod]
        public void DeployClassicAssistCopiesRuntimeAndRefreshesChangedFiles()
        {
            File.WriteAllText( Path.Combine( _sourceDirectory, "ClassicAssist.dll" ), "one" );
            Directory.CreateDirectory( Path.Combine( _sourceDirectory, "Data" ) );
            File.WriteAllText( Path.Combine( _sourceDirectory, "Data", "Properties.json" ), "{}" );

            ModDeployment.DeployClassicAssist( _clientDirectory, _sourceDirectory );

            string target = ModDeployment.GetClassicAssistPluginDirectory( _clientDirectory );

            Assert.AreEqual( "one", File.ReadAllText( Path.Combine( target, "ClassicAssist.dll" ) ) );
            Assert.AreEqual( "{}", File.ReadAllText( Path.Combine( target, "Data", "Properties.json" ) ) );

            File.WriteAllText( Path.Combine( _sourceDirectory, "ClassicAssist.dll" ), "two" );
            File.SetLastWriteTimeUtc( Path.Combine( _sourceDirectory, "ClassicAssist.dll" ), DateTime.UtcNow.AddMinutes( 1 ) );

            ModDeployment.DeployClassicAssist( _clientDirectory, _sourceDirectory );

            Assert.AreEqual( "two", File.ReadAllText( Path.Combine( target, "ClassicAssist.dll" ) ) );
        }
    }
}
