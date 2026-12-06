using System;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.Xaml.Interactions.Core;
using Avalonia.Xaml.Interactivity;
using ClassicAssist.Shared.UI.Behaviours;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClassicAssist.Tests
{
    [TestClass]
    public class XamlBehaviorsRuntimeTests
    {
        private static readonly HeadlessUnitTestSession SESSION = HeadlessTestSession.Session;

        [TestMethod]
        public async Task WillPopulateXamlWithInteractionBehaviors()
        {
            await SESSION.Dispatch( () =>
            {
                const string xaml = """
                                    <Button xmlns="https://github.com/avaloniaui"
                                            xmlns:Interaction="using:Avalonia.Xaml.Interactivity"
                                            xmlns:b="clr-namespace:ClassicAssist.Shared.UI.Behaviours;assembly=ClassicAssist.Shared">
                                      <Interaction.Behaviors>
                                        <b:CloseOnClickBehaviour />
                                      </Interaction.Behaviors>
                                    </Button>
                                    """;

                Button button = AvaloniaRuntimeXamlLoader.Parse<Button>( xaml );

                BehaviorCollection behaviors = Interaction.GetBehaviors( button );

                Assert.AreEqual( 1, behaviors.Count );
                Assert.IsInstanceOfType( behaviors[ 0 ], typeof( CloseOnClickBehaviour ) );
            }, CancellationToken.None );
        }

        [TestMethod]
        public async Task WillPopulateXamlWithEventTriggerAndCommandAction()
        {
            await SESSION.Dispatch( () =>
            {
                const string xaml = """
                                    <StackPanel xmlns="https://github.com/avaloniaui"
                                                xmlns:Interaction="using:Avalonia.Xaml.Interactivity"
                                                xmlns:core="using:Avalonia.Xaml.Interactions.Core">
                                      <Interaction.Behaviors>
                                        <core:EventTriggerBehavior EventName="DoubleTapped">
                                          <core:InvokeCommandAction />
                                        </core:EventTriggerBehavior>
                                      </Interaction.Behaviors>
                                    </StackPanel>
                                    """;

                StackPanel panel = AvaloniaRuntimeXamlLoader.Parse<StackPanel>( xaml );

                BehaviorCollection behaviors = Interaction.GetBehaviors( panel );

                EventTriggerBehavior trigger = behaviors.OfType<EventTriggerBehavior>().FirstOrDefault();

                Assert.IsNotNull( trigger );
                Assert.AreEqual( "DoubleTapped", trigger.EventName );
            }, CancellationToken.None );
        }

        [TestMethod]
        public async Task WillAttachAndDetachBehaviorWithVisualTree()
        {
            await SESSION.Dispatch( () =>
            {
                Window window = new Window();
                Button button = new Button();
                CloseOnClickBehaviour behavior = new CloseOnClickBehaviour();

                Interaction.GetBehaviors( button ).Add( behavior );
                window.Content = button;
                window.Show();

                Assert.AreEqual( button, behavior.AssociatedObject );

                window.Close();

                Assert.IsNull( behavior.AssociatedObject );
            }, CancellationToken.None );
        }

        [TestMethod]
        public async Task CloseOnClickBehaviourClosesWindowOnClick()
        {
            await SESSION.Dispatch( () =>
            {
                Window window = new Window();
                Button button = new Button();
                CloseOnClickBehaviour behavior = new CloseOnClickBehaviour();

                Interaction.GetBehaviors( button ).Add( behavior );
                window.Content = button;

                bool closed = false;
                window.Closed += ( _, _ ) => closed = true;

                window.Show();
                button.RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

                Assert.IsTrue( closed );
            }, CancellationToken.None );
        }

        private class ColumnWidthViewModel : INotifyPropertyChanged
        {
            private double _leftColumnWidth = 200;

            public double LeftColumnWidth
            {
                get => _leftColumnWidth;
                set
                {
                    _leftColumnWidth = value;
                    PropertyChanged?.Invoke( this, new PropertyChangedEventArgs( nameof( LeftColumnWidth ) ) );
                }
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }

        /// <summary>
        ///     Guards the GridSplitter "jumps to 0" fix: a <see cref="ColumnDefinition" /> has no DataContext and
        ///     Avalonia cannot convert <see cref="double" /> to <see cref="GridLength" />, so the width must be
        ///     supplied through a <c>BindingProxy</c> and the <c>DoubleToGridLengthConverter</c>.
        /// </summary>
        [TestMethod]
        public async Task ColumnWidthBindingResolvesThroughBindingProxy()
        {
            await SESSION.Dispatch( () =>
            {
                const string xaml = """
                                    <UserControl xmlns="https://github.com/avaloniaui"
                                                 xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                                                 xmlns:misc="clr-namespace:ClassicAssist.Misc;assembly=ClassicAssist"
                                                 xmlns:vc="clr-namespace:ClassicAssist.Shared.UI.ValueConverters;assembly=ClassicAssist.Shared">
                                      <UserControl.Resources>
                                        <ResourceDictionary>
                                          <misc:BindingProxy x:Key="Proxy" Data="{Binding}" />
                                          <vc:DoubleToGridLengthConverter x:Key="DoubleToGridLengthValueConverter" />
                                        </ResourceDictionary>
                                      </UserControl.Resources>
                                      <Grid>
                                        <Grid.ColumnDefinitions>
                                          <ColumnDefinition Width="{Binding Data.LeftColumnWidth, Source={StaticResource Proxy}, Converter={StaticResource DoubleToGridLengthValueConverter}}" />
                                          <ColumnDefinition Width="5" />
                                          <ColumnDefinition Width="*" />
                                        </Grid.ColumnDefinitions>
                                        <Border Grid.Column="0" Background="Green" />
                                        <GridSplitter Grid.Column="1" Width="5" HorizontalAlignment="Stretch" />
                                        <Border Grid.Column="2" Background="Red" />
                                      </Grid>
                                    </UserControl>
                                    """;

                UserControl control = AvaloniaRuntimeXamlLoader.Parse<UserControl>( xaml );
                ColumnWidthViewModel viewModel = new ColumnWidthViewModel();
                control.DataContext = viewModel;

                Window window = new Window { Width = 800, Height = 600, Content = control };
                window.Show();
                Dispatcher.UIThread.RunJobs();

                Grid grid = (Grid) control.Content;

                Assert.AreEqual( new GridLength( 200 ), grid.ColumnDefinitions[0].Width );
                Assert.AreEqual( 200, grid.ColumnDefinitions[0].ActualWidth, 1.0 );

                viewModel.LeftColumnWidth = 350;
                Dispatcher.UIThread.RunJobs();

                Assert.AreEqual( 350, grid.ColumnDefinitions[0].ActualWidth, 1.0 );

                window.Close();
            }, CancellationToken.None );
        }
    }
}
