using FlightStreamDeck.Logics;
using FlightStreamDeck.SimConnectFSX;
using Microsoft.Extensions.Logging;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;

namespace FlightStreamDeck.AddOn
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly IFlightConnector flightConnector;
        private readonly IEventRegistrar eventRegistrar;
        private readonly ILogger<MainWindow> logger;
        private readonly ThrottlingLogic throttlingLogic;
        private IntPtr Handle;

        public MainWindow(IFlightConnector flightConnector, IEventRegistrar eventRegistrar, ILogger<MainWindow> logger, ThrottlingLogic throttlingLogic)
        {
            InitializeComponent();
            this.flightConnector = flightConnector;
            this.eventRegistrar = eventRegistrar;
            this.logger = logger;
            this.throttlingLogic = throttlingLogic;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            this.Hide();

            // Initialize SimConnect
            if (flightConnector is SimConnectFlightConnector simConnect)
            {
                simConnect.Closed += SimConnect_Closed;

                // Create an event handle for the WPF window to listen for SimConnect events
                Handle = new WindowInteropHelper(sender as Window).Handle; // Get handle of main WPF Window
                var HandleSource = HwndSource.FromHwnd(Handle); // Get source of handle in order to add event handlers to it
                HandleSource.AddHook(HandleSimConnectHook);

                //var viewModel = ServiceProvider.GetService<MainViewModel>();

                try
                {
                    logger.LogDebug("Start connecting...");
                    await InitializeSimConnectAsync(simConnect);
                }
                catch (BadImageFormatException ex)
                {
                    logger.LogError(ex, "Cannot find SimConnect!");

                    var result = MessageBox.Show(this, "SimConnect not found. This component is needed to connect to Flight Simulator.\n" +
                        "Please download SimConnect from\n\nhttps://events-storage.flighttracker.tech/downloads/SimConnect.zip\n\n" +
                        "follow the ReadMe.txt in the zip file and try to start again.\n\nThis program will now exit.\n\nDo you want to open the SimConnect link above?",
                        "Needed component is missing",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Error);

                    if (result == MessageBoxResult.Yes)
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = "https://events-storage.flighttracker.tech/downloads/SimConnect.zip",
                                UseShellExecute = true
                            });
                        }
                        catch { }
                    }

                    App.Current.Shutdown(-1);
                }
            }
        }

        private IntPtr HandleSimConnectHook(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam, ref bool isHandled)
        {
            try
            {
                (flightConnector as SimConnectFlightConnector)?.HandleSimConnectEvents(message, ref isHandled);
                return IntPtr.Zero;
            }
            catch (BadImageFormatException)
            {
                return IntPtr.Zero;
            }
        }

        private async Task InitializeSimConnectAsync(SimConnectFlightConnector simConnect)
        {
            var retryDelay = new ConnectionRetryDelay(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(60));
            FlightSimulatorProcessInstance? activeSimulatorInstance = null;

            try
            {
                myNotifyIcon.Icon = new Icon("Images/button@2x.ico");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Cannot set System tray icon");
            }
            while (true)
            {
                var simulatorInstance = GetFlightSimulatorProcessInstance();

                // A failed SimConnect_Open leaks native Event handles in the
                // installed SimConnect runtime. Do not call it repeatedly while
                // no supported Flight Simulator process is running.
                if (simulatorInstance == null)
                {
                    activeSimulatorInstance = null;
                    retryDelay.Reset();
                    await Task.Delay(5000).ConfigureAwait(true);
                    continue;
                }

                if (activeSimulatorInstance == null || activeSimulatorInstance.Value != simulatorInstance.Value)
                {
                    activeSimulatorInstance = simulatorInstance;
                    retryDelay.Reset();
                }

                try
                {
                    simConnect.Initialize(Handle);
                    eventRegistrar.ReInitializeEvents();
                    try
                    {
                        myNotifyIcon.Icon = new Icon("Images/button_active@2x.ico");
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Cannot set System tray icon");
                    }

                    simConnect.Send("Connected to Stream Deck plugin");
                    break;
                }
                catch (COMException ex)
                {
                    logger.LogTrace(ex, "SimConnect error.");
                    await Task.Delay(retryDelay.GetDelayAfterFailure()).ConfigureAwait(true);
                }
            }
        }

        private static FlightSimulatorProcessInstance? GetFlightSimulatorProcessInstance()
        {
            return GetProcessInstance("FlightSimulator") ?? GetProcessInstance("FlightSimulator2024");
        }

        private static FlightSimulatorProcessInstance? GetProcessInstance(string processName)
        {
            var processes = Process.GetProcessesByName(processName);
            try
            {
                foreach (var process in processes)
                {
                    try
                    {
                        return new FlightSimulatorProcessInstance(processName, process.Id, process.StartTime.ToUniversalTime());
                    }
                    catch (InvalidOperationException)
                    {
                        // The process exited while it was being inspected.
                    }
                    catch (Win32Exception)
                    {
                        // Process details were inaccessible; try another instance.
                    }
                }

                return null;
            }
            finally
            {
                foreach (var process in processes)
                {
                    process.Dispose();
                }
            }
        }

        private readonly record struct FlightSimulatorProcessInstance(string ProcessName, int ProcessId, DateTime StartTimeUtc);

        private void SimConnect_Closed(object? sender, EventArgs e)
        {
            logger.LogDebug("SimConnect is closed.");
            throttlingLogic.RunAsync(async () =>
            {
                logger.LogDebug("Start reconnecting...");
                if (sender is SimConnectFlightConnector simConnect)
                {
                    await InitializeSimConnectAsync(simConnect);
                }
            }).Forget();
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            myNotifyIcon.Dispose();
        }
    }
}
