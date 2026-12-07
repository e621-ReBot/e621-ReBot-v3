using CefSharp;
using e621_ReBot_v3.CustomControls;
using e621_ReBot_v3.Modules;
using e621_ReBot_v3.Modules.Converter;
using e621_ReBot_v3.Modules.Downloader;
using e621_ReBot_v3.Modules.Uploader;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace e621_ReBot_v3
{
    public partial class Window_Main : Custom_Window
    {
        internal static Window_Main? _RefHolder;
        public Window_Main()
        {
            InitializeComponent();
            _RefHolder = this;
            App.SetWindow2Square(this);

#if DEBUG
            AppSettings.DevMode = true;
#endif

            Credit_StackPanel.Visibility = Visibility.Hidden;
            ReBot_Menu_ListBox.Visibility = Visibility.Hidden;
            MakeUpdate_WButton.Visibility = Visibility.Hidden;
            Update_TextBlock.Visibility = Visibility.Hidden;
            Tooltip_Border.Visibility = Visibility.Hidden;
            GB_Left.Visibility = Visibility.Hidden;
            GB_Right.Visibility = Visibility.Hidden;
            GBTB_Center.Visibility = Visibility.Hidden;
            GBTB_Left.Visibility = Visibility.Hidden;
            GBTB_Right.Visibility = Visibility.Hidden;
            GTBD_Change.Opacity = 0;
            GTBU_Change.Opacity = 0;
            JobImport_TextBlock.Visibility = Visibility.Hidden;
            Upload_ProgressCanvas.Visibility = Visibility.Hidden;
            SB_APIKey.IsEnabled = false;
            Upload_CheckBox.IsEnabled = false;

            DateTime HolidaysStart = new DateTime(DateTime.UtcNow.Year, 12, 24);
            DateTime HolidaysEnd = HolidaysStart.AddDays(13);
            if (DateTime.UtcNow > HolidaysStart && DateTime.UtcNow < HolidaysEnd)
            {
                SantaHat1.Visibility = Visibility.Visible;
                SantaHat2.Visibility = Visibility.Visible;
            }
            ScrollDisableTimer.Tick += ScrollDisableTimer_Tick;

            AppSettings.LoadSettings();

            if (AppSettings.BigMode)
            {
                Width = 1920;
                Height = 1032;
                Grid_ItemLimit = 32;
                //Grid_GridVEPanel.Margin = new Thickness(8, 16, 0, 16);
            }
        }

        #region "Window"

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ReBot_Title.Text = $"e621 ReBot v{Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version} Beta";
            ReBot_Title.Tag = ReBot_Title.Text;
            if (!AppSettings.SingleInstance && App.AppMutex != null) ReBot_Title.Text = $"{ReBot_Title.Tag} [Primary]";

            ReBot_Menu_ListBox.SelectionChanged += ReBot_Menu_SelectionChanged;
            GBU_Upload.IsEnabledChanged += GBU_Upload_IsEnabledChanged;
            GBD_Download.IsEnabledChanged += GBD_Download_IsEnabledChanged;
            GB_Clear.IsEnabledChanged += GB_Clear_IsEnabledChanged;

            AppSettings.SetLoadedSettings();
        }

        //Like Shown
        private async void Window_ContentRendered(object sender, EventArgs e)
        {
            if (AppSettings.FirstRun)
            {
                await Module_Updater.Check4Update();
                ReBot_Menu_ListBox.Visibility = Visibility.Visible;
                Module_Tutorial.Step_0();
            }
            else
            {
                if (App.AppMutex != null)
                {
                    Module_Updater.PreUpdateCheck();
                    if (string.IsNullOrEmpty(AppSettings.APIKey))
                    {
                        SB_APIKey.IsEnabled = true;
                    }
                    else
                    {
                        Module_e621APIController.ToggleStatus(); //Turns it on.
                    }
                }
            }

            ModuleEnabler();
            ErrorReporter();

            if (!string.IsNullOrEmpty(AppSettings.Note)) new Window_Notes().ShowDialog();
        }

        private void Window_Activated(object sender, EventArgs e)
        {
            MoverRectangle.Focus();
        }

        private void ModuleEnabler()
        {
            Module_e621APIController.StartTheController();
            Module_Grabber.Start(); //Make it load on main thread, bug fix.
            Module_Downloader.Start(); //Make it load on main thread, bug fix.
            Task.Run(() => Window_PoolWatcher.PoolWatcher_Check4New());
            if (AppSettings.Download_SkipSameFileNames) SkipSameFilesWork(true, true);

            //Disable stuff for secondary instances
            if (App.AppMutex == null)
            {
                ListBoxItem_Browser.IsEnabled = false;
                ListBoxItem_Browser.Visibility = Visibility.Collapsed;
                Module_Uploader._UploadTimer.Stop();
                Module_Uploader._UploadTimer = new DispatcherTimer(); //new timer, so like removing events from previous one
                Upload_CheckBox.IsChecked = false;
                Upload_CheckBox.IsEnabled = false;
                SB_APIKey.IsEnabled = false;

                ReBot_Menu_ListBox.Visibility = Visibility.Visible;
                return;
            }

            if (!string.IsNullOrEmpty(AppSettings.APIKey))
            {
                Task.Run(() => Module_Credit.Credit_CheckAll());
            }
        }

        private bool DeleteLogAfterCopy = false;
        private async void ErrorReporter()
        {
            if (!File.Exists("ReBotErrorLog.txt")) return;

            MessageBoxResult MessageBoxResultTemp = MessageBox.Show(this, "I found an error log! You should report it to my maker. Do you want me to copy it to your clipboard?", "e621 ReBot", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.Yes);
            if (MessageBoxResultTemp == MessageBoxResult.Yes)
            {
                if (await TryCopyToClipboardAsync(File.ReadAllText("ReBotErrorLog.txt")))
                {
                    DeleteLogAfterCopy = true;
                    return;
                }
                MessageBox.Show(this, "Clipboard is locked.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK);
            }
        }

        internal static async Task<bool> TryCopyToClipboardAsync(string text)
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            Thread thread = new Thread(() =>
            {
                for (int i = 0; i < 3; i++)
                {
                    try
                    {
                        Clipboard.SetDataObject(text); //SetText only on user action
                        tcs.SetResult(true);
                        return;
                    }
                    catch (ExternalException ex)
                    {
                        //want to handle it somehow?
                    }
                    catch (Exception ex)
                    {
                        tcs.SetException(ex);
                        return;
                    }
                    Thread.Sleep(1000);
                }
                tcs.SetResult(false);
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();

            return await tcs.Task;
        }

        private void MoverRectangle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            DragMove();
        }

        private void FormButton_Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        internal Process? UploadQueueProcess;
        internal Process? ConversionQueueProcess;
        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (Module_Uploader._2Upload_MediaItems.Count > 0 || Module_Downloader._2Download_DownloadItems.Count > 0) //cTreeView_ConversionQueue.Nodes.Count > 0
            {
                MessageBoxResult MessageBoxResultTemp = MessageBox.Show(this, "There are currently some jobs active, are you sure you want to close me?", "e621 ReBot", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                if (MessageBoxResultTemp == MessageBoxResult.No)
                {
                    e.Cancel = true;
                    return;
                }
            }

            if (Module_CefSharp.CefSharpBrowser != null)
            {
                Module_CefSharp.CefSharpBrowser.Dispose();
                Cef.Shutdown();
            }

            AppSettings.SaveSettings();

            if (UploadQueueProcess != null) UploadQueueProcess.Kill();
            if (ConversionQueueProcess != null) ConversionQueueProcess.Kill();

            if (DeleteLogAfterCopy && File.Exists("ReBotErrorLog.txt")) File.Delete("ReBotErrorLog.txt");
        }

        private void FormButton_Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void ButtonNavTag_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(((Button)sender).Tag.ToString()) { UseShellExecute = true });
        }

        private void ReBot_e6Button_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (Module_CefSharp.CefSharpBrowser != null)
            {
                Module_CefSharp.CefSharpBrowser.LoadUrl("https://e621.net/");
                ReBot_Menu_ListBox.SelectedIndex = 1;
            }
            else
            {
                Process.Start(new ProcessStartInfo("https://e621.net/") { UseShellExecute = true });
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (ReBot_TabControl.SelectedIndex == 2)
            {
                switch (e.Key)
                {
                    case Key.Left:
                        {
                            if (GB_Left.IsVisible) GB_Left.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            break;
                        }

                    case Key.Right:
                        {
                            if (GB_Right.IsVisible) GB_Right.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            break;
                        }
                }
                if (_SelectedGridVE != null)
                {
                    switch (e.Key)
                    {
                        case Key.E:
                        case Key.Q:
                        case Key.S:
                            {
                                _SelectedGridVE.ChangeRating(e.Key.ToString());
                                if (Window_Preview._RefHolder != null && ReferenceEquals(_SelectedGridVE._MediaItemRef, Window_Preview._RefHolder.MediaItemHolder))
                                {
                                    Window_Preview._RefHolder.SetRatingColour();
                                }
                                break;
                            }

                        case Key.Delete:
                            {
                                //if (cTreeView_UploadQueue.Nodes.ContainsKey((string)_Selected_e6GridVE._DataRowReference["Grab_MediaURL"]))
                                //{
                                //    MessageBox.Show("Image can't be removed while it is queued for upload.", "e621 ReBot", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                //}
                                _SelectedGridVE.GettingDestroyed = true;
                                //_SelectedGridVE.IsSelected = false; //Want to keep the Selection border?
                                _SelectedGridVE.AnimateScaleOut();
                                _SelectedGridVE = null;
                                break;
                            }

                        case Key.OemPlus:
                        case Key.Add:
                            {
                                if (_SelectedGridVE.cUpload_CheckBox.IsVisible) _SelectedGridVE.cUpload_CheckBox.IsChecked = true;
                                break;
                            }

                        case Key.NumPad1:
                        case Key.D1:
                            {
                                _SelectedGridVE.cDL_CheckBox.IsChecked = true;
                                break;
                            }

                        case Key.OemMinus:
                        case Key.Subtract:
                            {
                                if (_SelectedGridVE.cUpload_CheckBox.IsVisible) _SelectedGridVE.cUpload_CheckBox.IsChecked = false;
                                break;
                            }

                        case Key.NumPad0:
                        case Key.D0:
                            {
                                _SelectedGridVE.cDL_CheckBox.IsChecked = false;
                                break;
                            }

                        case Key.T:
                            {
                                if (_SelectedGridVE != null)
                                {
                                    if (Window_Tagger._RefHolder != null) Window_Tagger._RefHolder.Close();
                                    Point GridPoint = _SelectedGridVE.PointToScreen(new Point(0, 0));
                                    Window_Tagger.OpenTagger(this, _SelectedGridVE._MediaItemRef, new Point(GridPoint.X + 200, GridPoint.Y), true, true);
                                }
                                break;
                            }
                    }
                }
            }
        }

        #endregion

        // - - - - - - - - - - - - - - - -

        #region "Menu"

        private void ReBot_Menu_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ReBot_TabControl.SelectedIndex = ReBot_Menu_ListBox.SelectedIndex;
            TooltipSetter();
        }

        private void TooltipSetter()
        {
            switch (ReBot_TabControl.SelectedIndex)
            {
                case 2:
                    {
                        Tooltip_Border.ToolTip = "Scroll the mouse or press Left/Right arrows to scroll through pages.\n----------------\nMedia controls:\n* Click on media to de/select.\n* Double-click to view.\n* Ctrl+click to navigate to Source.\n* Alt+click to navigate to Source with default browser.\n* Right click for more options.\nWhile selected:\n* Press Q, S or E to change rating.\n* +, - to toggle upload selection.\n* 1, 0 to toggle download selection.\n* T to open Tagger.\n* Del to remove media.";
                        Tooltip_Border.Visibility = Visibility.Visible;
                        break;
                    }

                default:
                    {
                        Tooltip_Border.Visibility = Visibility.Hidden;
                        break;
                    }
            }
        }

        internal bool InitStarted = false;

        internal void ListBoxItem_Browser_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (InitStarted == false && Module_CefSharp.CefSharpBrowser == null)
            {
                InitStarted = true;
                if (BrowserControl._RefHolder != null) BrowserControl._RefHolder.InitilizeBrowser();
            }
        }

        #endregion

        // - - - - - - - - - - - - - - - -

        #region "Welcome"

        private void Notes_WButton_Click(object sender, RoutedEventArgs e)
        {
            new Window_Notes().ShowDialog();
        }

        private void MakeUpdate_WButton_Click(object sender, RoutedEventArgs e)
        {
            Module_Updater.CreateUpdateZip();
        }

        #endregion

        // - - - - - - - - - - - - - - - -


        #region "Grid"

        internal readonly int Grid_ItemLimit = 18;
        internal int Grid_ItemStartIndex = 0;
        internal int Grid_LastIndexCheck = 0;
        internal void Grid_Populate(bool SkipAnimation = false)
        {
            int Items2Show = Math.Min(Module_Grabber._Grabbed_MediaItems.Count - Grid_ItemStartIndex, Grid_ItemLimit);
            if (Items2Show == 0 || Module_Grabber._Grabbed_MediaItems.Count == 0)
            {
                Grid_GridVEPanel.Children.Clear();
                Grid_Paginator();
                return;
            }
            if (Items2Show == Grid_GridVEPanel.Children.Count)
            {
                if (Grid_LastIndexCheck == Grid_ItemStartIndex)
                {
                    Grid_Paginator();
                    return;
                }
                Grid_LastIndexCheck = Grid_ItemStartIndex;
            }
            else
            {
                if (Items2Show > Grid_GridVEPanel.Children.Count)
                {
                    int Items2Create = Math.Min(Module_Grabber._Grabbed_MediaItems.Count - Grid_ItemStartIndex - Grid_GridVEPanel.Children.Count, Grid_ItemLimit - Grid_GridVEPanel.Children.Count);
                    for (int x = 0; x < Items2Create; x++)
                    {
                        int ScaleValue = SkipAnimation ? 1 : 0;
                        GridVE GridVETemp = new GridVE(ScaleValue);

                        if (Grid_ItemLimit > 20) //big mode
                        {
                            GridVETemp.Margin = new Thickness(6, 8, 6, 8);
                            GridVETemp.Width = 220;
                            GridVETemp.Height = 220;
                        }

                        Grid_GridVEPanel.Children.Add(GridVETemp);
                        if (!SkipAnimation) GridVETemp.AnimateScaleIn();
                    }
                }
                else
                {
                    Grid_GridVEPanel.Children.RemoveRange(Items2Show - 1, Grid_GridVEPanel.Children.Count - Items2Show);
                }
            }
            if (Grid_GridVEPanel.Children.Count > 0)
            {
                int MediaItemIndexTracker = Grid_ItemStartIndex;
                MediaItem? MediaItemTemp;
                foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
                {
                    MediaItemTemp = Module_Grabber._Grabbed_MediaItems[MediaItemIndexTracker];
                    if (!ReferenceEquals(GridVETemp._MediaItemRef, MediaItemTemp))
                    {
                        GridVETemp._MediaItemRef = MediaItemTemp;
                        GridVETemp.LoadMediaItem(); //Will change selection
                        if (ReferenceEquals(_SelectedGridVE, GridVETemp))
                        {
                            //ChangeGridVESelection(_SelectedGridVE);
                            _SelectedGridVE = null;
                        }
                    }
                    MediaItemIndexTracker++;
                }
            }
            Grid_Paginator();
        }

        internal void Grid_Paginator()
        {
            int itemCount = Module_Grabber._Grabbed_MediaItems.Count;
            int childCount = Grid_GridVEPanel.Children.Count;
            int totalPages = (int)Math.Ceiling((double)itemCount / Grid_ItemLimit);
            int currentPage = Grid_ItemStartIndex / Grid_ItemLimit + 1;

            bool hasItems = childCount > 0;
            bool hasPrevious = currentPage > 1;
            bool hasNext = currentPage < totalPages;

            GBTB_Center.Text = $"{currentPage} / {totalPages}";
            GBTB_Center.Visibility = totalPages > 1
                ? Visibility.Visible
                : Visibility.Hidden;

            GBTB_Left.Text = (currentPage - 1).ToString();
            GB_Left.Visibility = hasPrevious
                ? Visibility.Visible
                : Visibility.Hidden;

            GBTB_Right.Text = (currentPage + 1).ToString();
            GB_Right.Visibility = hasNext
                ? Visibility.Visible
                : Visibility.Hidden;

            GB_Clear.IsEnabled = hasItems;

            GB_Export.IsEnabled = hasItems;

            Grid_GridVEPanel.Visibility = hasItems
                ? Visibility.Visible
                : Visibility.Hidden;
        }

        private void GB_Left_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            GBTB_Left.Visibility = GB_Left.Visibility;
        }

        private void GB_Right_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            GBTB_Right.Visibility = GB_Right.Visibility;
        }

        private readonly DispatcherTimer ScrollDisableTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private void ScrollDisableTimer_Tick(object? sender, EventArgs e)
        {
            ScrollDisableTimer.Stop();
            ReBot_GridTab.MouseWheel += ReBot_GridTab_MouseWheel;
        }

        private void ReBot_GridTab_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            ReBot_GridTab.MouseWheel -= ReBot_GridTab_MouseWheel;
            if (e.Delta > 0) // Up / Left
            {
                if (GB_Left.IsVisible) GB_Left.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            else
            {
                if (GB_Right.IsVisible) GB_Right.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            ScrollDisableTimer.Start();
        }

        private void GB_Left_Click(object sender, RoutedEventArgs e)
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                Grid_ItemStartIndex = 0;
            }
            else
            {
                Grid_ItemStartIndex -= Grid_ItemLimit;
            }
            if (_SelectedGridVE != null) _SelectedGridVE.ToggleSelection();
            Grid_Populate(true);
        }

        private void GB_Right_Click(object sender, RoutedEventArgs e)
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                int LastPageItems = Module_Grabber._Grabbed_MediaItems.Count % Grid_ItemLimit;
                Grid_ItemStartIndex = Module_Grabber._Grabbed_MediaItems.Count - (LastPageItems == 0 ? Grid_ItemLimit : LastPageItems); //In C#, integer division is truncated before any multiplication happens which is what is needed but not entirely clear from single line.
            }
            else
            {
                Grid_ItemStartIndex += Grid_ItemLimit;
            }
            if (_SelectedGridVE != null) _SelectedGridVE.ToggleSelection();
            Grid_Populate(true);
        }

        private async void GB_Clear_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (AppSettings.GridAltClear_DoubleClick)
            {
                if (e.ClickCount != 2) return;
            }

            bool ClearAll = true;
            if (ClearAll && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                await Task.Run(() =>
                {
                    lock (Module_Grabber._Grabbed_MediaItems)
                    {
                        int GridItemCount = Grid_GridVEPanel.Dispatcher.Invoke(() => { return Grid_GridVEPanel.Children.Count; });
                        for (int i = Grid_ItemStartIndex + GridItemCount - 1; i >= Grid_ItemStartIndex; i--)
                        {
                            MediaItem? MediaItemTemp = Module_Grabber._Grabbed_MediaItems[i];
                            DownloadCounter += MediaItemTemp.DL_Queued ? -1 : 0;
                            UploadCounter += MediaItemTemp.UP_Queued ? -1 : 0;
                            Module_Grabber._Grabbed_MediaItems.RemoveAt(i);
                        }
                    }
                });
                ClearAll = false;
            }

            if (ClearAll && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                await Task.Run(() =>
                {
                    lock (Module_Grabber._Grabbed_MediaItems)
                    {
                        for (int i = Module_Grabber._Grabbed_MediaItems.Count - 1; i >= 0; i--)
                        {
                            MediaItem? MediaItemTemp = Module_Grabber._Grabbed_MediaItems[i];
                            DownloadCounter += MediaItemTemp.DL_Queued ? -1 : 0;
                            if (MediaItemTemp.UP_UploadedID != null)
                            {
                                Module_Grabber._Grabbed_MediaItems.RemoveAt(i);
                            }
                        }
                    }
                });
                ClearAll = false;
            }

            if (ClearAll)
            {
                if (AppSettings.GridAltClear_Confirmation)
                {
                    MessageBoxResult MessageBoxResultTemp = MessageBox.Show(this, "Are you sure you want to clear the grid?", "e621 ReBot", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                    if (MessageBoxResultTemp != MessageBoxResult.Yes) return;
                }

                await Task.Run(() =>
                {
                    lock (Module_Grabber._Grabbed_MediaItems)
                    {
                        Module_Grabber._Grabbed_MediaItems.Clear();
                    }
                });

                Grid_GridVEPanel.Children.Clear();
                Grid_ItemStartIndex = 0;
                UploadCounter = 0;
                DownloadCounter = 0;
                Grid_Paginator();
            }
            else
            {
                int CurrentPage = Grid_ItemStartIndex / Grid_ItemLimit;
                int NewEndPage = (int)Math.Floor((float)Module_Grabber._Grabbed_MediaItems.Count / Grid_ItemLimit - 0.01);
                NewEndPage = NewEndPage < CurrentPage ? NewEndPage : CurrentPage;
                Grid_ItemStartIndex = NewEndPage * Grid_ItemLimit;
                Grid_LastIndexCheck = -1;
                Grid_Populate();
            }

            if (Window_Preview._RefHolder != null && Module_Grabber._Grabbed_MediaItems.Count > 0 && !Module_Grabber._Grabbed_MediaItems.Contains(Window_Preview._RefHolder.MediaItemHolder)) Window_Preview._RefHolder.Close();

            UploadCounterChange(0);
            DownloadCounterChange(0);
            //GB_Clear.IsEnabled = Grid_GridVEPanel.Children.Count != 0;     

            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        private void GB_Clear_IsEnabledChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            GBD_Select.IsEnabled = GB_Clear.IsEnabled;
            GBD_Inverse.IsEnabled = GB_Clear.IsEnabled;
            GBU_Select.IsEnabled = GB_Clear.IsEnabled;
            GBU_Inverse.IsEnabled = GB_Clear.IsEnabled;
        }

        internal GridVE? _SelectedGridVE;
        internal void ChangeGridVESelection(GridVE GridVERef)
        {
            if (GridVERef.IsSelected)
            {
                if (_SelectedGridVE != null && !ReferenceEquals(_SelectedGridVE, GridVERef)) _SelectedGridVE.ToggleSelection();
                _SelectedGridVE = GridVERef;
            }
            else
            {
                _SelectedGridVE = null;
            }
        }

        internal int UploadCounter = 0;
        internal void UploadCounterChange(int byValue)
        {
            if (App.AppMutex == null) return;

            UploadCounter += byValue;
            GBU_Upload.IsEnabled = UploadCounter > 0 && Module_e621APIController.APIEnabled;
        }

        private void GBU_Upload_Click(object sender, RoutedEventArgs e)
        {
            Module_Uploader.UploadButtonClick(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        }

        private void GBU_Upload_IsEnabledChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            GBU_Unselect.IsEnabled = GBU_Upload.IsEnabled;
        }

        private void GBU_Select_Click(object sender, RoutedEventArgs e)
        {
            if (Module_Grabber._Grabbed_MediaItems.Count == 0) return;
            foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
            {
                if (GridVETemp.cUpload_CheckBox.IsEnabled) GridVETemp.cUpload_CheckBox.IsChecked = true;
            }
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                UploadCounter = 0;
                foreach (MediaItem MediaItemTemp in Module_Grabber._Grabbed_MediaItems)
                {
                    if (MediaItemTemp.UP_UploadedID == null)
                    {
                        MediaItemTemp.UP_Queued = true;
                        UploadCounter++;
                    }
                    else
                    {
                        MediaItemTemp.UP_Queued = false;
                    }
                }
                UploadCounterChange(0);
            }
        }

        private void GBU_Inverse_Click(object sender, RoutedEventArgs e)
        {
            if (Module_Grabber._Grabbed_MediaItems.Count == 0) return;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                foreach (MediaItem MediaItemTemp in Module_Grabber._Grabbed_MediaItems)
                {
                    if (MediaItemTemp.UP_UploadedID == null)
                    {
                        MediaItemTemp.UP_Queued = !MediaItemTemp.UP_Queued;
                        UploadCounter += MediaItemTemp.UP_Queued ? 1 : -1;
                    }
                }
                foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
                {
                    if (GridVETemp.cUpload_CheckBox.IsEnabled)
                    {
                        GridVETemp.GridVEIsLoading = true;
                        GridVETemp.cUpload_CheckBox.IsChecked = GridVETemp._MediaItemRef.UP_Queued;
                        GridVETemp.GridVEIsLoading = false;
                    }
                }
                UploadCounterChange(0);
            }
            else
            {
                foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
                {
                    if (GridVETemp.cUpload_CheckBox.IsEnabled) GridVETemp.cUpload_CheckBox.IsChecked = !GridVETemp.cUpload_CheckBox.IsChecked;
                }
            }
        }

        private void GBU_Unselect_Click(object sender, RoutedEventArgs e)
        {
            if (Module_Grabber._Grabbed_MediaItems.Count == 0) return;
            foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
            {
                GridVETemp.cUpload_CheckBox.IsChecked = false;
            }
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                foreach (MediaItem MediaItemTemp in Module_Grabber._Grabbed_MediaItems)
                {
                    MediaItemTemp.UP_Queued = false;
                }
                UploadCounter = 0;
                GBU_Upload.IsEnabled = false;
            }
        }

        internal int DownloadCounter = 0;
        internal void DownloadCounterChange(int byValue)
        {
            DownloadCounter += byValue;
            GBD_Download.IsEnabled = DownloadCounter > 0;
        }

        private async void GBD_Download_Click(object sender, RoutedEventArgs e)
        {
            int DownloadAdditionCounter = 0;

            string? SpecialSaveFolder = Module_Downloader.SelectFolderPopup(string.Empty);

            IEnumerable<MediaItem> MediaItemList = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? Module_Grabber._Grabbed_MediaItems.Skip(Grid_ItemStartIndex).Take(Grid_ItemLimit) : Module_Grabber._Grabbed_MediaItems;

            //lock should already be in background thread as the task is done in background
            await Task.Run(() =>
            {
                lock (Module_Downloader._2Download_DownloadItems)
                {
                    foreach (MediaItem? MediaItemTemp in MediaItemList)
                    {
                        if (MediaItemTemp.DL_Queued)
                        {
                            if (Module_Downloader.CheckDownloadQueue4Duplicate(MediaItemTemp.Grab_MediaURL)) continue;

                            Module_Downloader.AddDownloadItem2Queue(
                                PageURL: MediaItemTemp.Grab_PageURL,
                                MediaURL: MediaItemTemp.Grab_MediaURL,
                                ThumbnailURL: MediaItemTemp.Grab_ThumbnailURL,
                                Artist: MediaItemTemp.Grab_Artist,
                                Title: MediaItemTemp.Grab_Title,
                                MediaFormat: MediaItemTemp.Grid_MediaFormat,
                                MediaItemRef: MediaItemTemp,
                                DL_Folder: SpecialSaveFolder, //Save to user specified folder
                                DL_Size: MediaItemTemp.Grid_MediaByteLength,
                                LockDLList: false);
                            DownloadAdditionCounter++;
                        }
                    }
                }
            });

            Module_Downloader.UpdateDownloadTreeView();
            GTBD_Change.Text = $"+{DownloadAdditionCounter}";
            ((Storyboard)this.FindResource("FadeAnimation")).Begin(GTBD_Change);
        }

        private void GBD_Download_IsEnabledChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            GBD_Unselect.IsEnabled = GBD_Download.IsEnabled;
        }

        private void GBD_Select_Click(object sender, RoutedEventArgs e)
        {
            if (Module_Grabber._Grabbed_MediaItems.Count == 0) return;
            foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
            {
                GridVETemp.cDL_CheckBox.IsChecked = true;
            }
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                foreach (MediaItem MediaItemTemp in Module_Grabber._Grabbed_MediaItems)
                {
                    MediaItemTemp.DL_Queued = true;
                }
                DownloadCounter = Module_Grabber._Grabbed_MediaItems.Count;
                GBD_Download.IsEnabled = true;
            }
        }

        private void GBD_Inverse_Click(object sender, RoutedEventArgs e)
        {
            if (Module_Grabber._Grabbed_MediaItems.Count == 0) return;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                foreach (MediaItem MediaItemTemp in Module_Grabber._Grabbed_MediaItems)
                {
                    MediaItemTemp.DL_Queued = !MediaItemTemp.DL_Queued;
                    DownloadCounter += MediaItemTemp.DL_Queued ? 1 : -1;
                }
                foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
                {
                    GridVETemp.GridVEIsLoading = true;
                    GridVETemp.cDL_CheckBox.IsChecked = GridVETemp._MediaItemRef.DL_Queued;
                    GridVETemp.GridVEIsLoading = false;
                }
                DownloadCounterChange(0);
            }
            else
            {
                foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
                {
                    GridVETemp.cDL_CheckBox.IsChecked = !GridVETemp.cDL_CheckBox.IsChecked;
                }
            }
        }

        private void GBD_Unselect_Click(object sender, RoutedEventArgs e)
        {
            if (Module_Grabber._Grabbed_MediaItems.Count == 0) return;
            foreach (GridVE GridVETemp in Grid_GridVEPanel.Children)
            {
                GridVETemp.cDL_CheckBox.IsChecked = false;
            }
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                foreach (MediaItem MediaItemTemp in Module_Grabber._Grabbed_MediaItems)
                {
                    MediaItemTemp.DL_Queued = false;
                }
                DownloadCounter = 0;
                GBD_Download.IsEnabled = false;
            }
        }

        private void GB_Import_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog OpenFileDialogTemp = new OpenFileDialog
            {
                Title = "Import Grid Session",
                InitialDirectory = AppContext.BaseDirectory,
                Filter = "Grid Session files (*.GS)|*.GS"
            };
            if (OpenFileDialogTemp.ShowDialog() == false) return;

            bool ClearGrid = false;
            if (Module_Grabber._Grabbed_MediaItems.Count > 0)
            {
                MessageBoxResult MessageBoxResultTemp = MessageBox.Show("Do you want to append the imported items to the current grid session?\n\nYes = Append\nNo = Replace", "Import Grid Session", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, defaultResult: MessageBoxResult.Cancel);
                if (MessageBoxResultTemp == MessageBoxResult.Cancel) return;
            }

            string ImportGridSession = File.ReadAllText(OpenFileDialogTemp.FileName);
            List<MediaItem>? ImportedMediaItems;
            try
            {
                ImportedMediaItems = JsonConvert.DeserializeObject<List<MediaItem>>(ImportGridSession);

                if (ImportedMediaItems == null) return;
            }
            catch (Exception)
            {
                MessageBox.Show("The selected Grid Session file is invalid or corrupted.", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            lock (Module_Grabber._Grabbed_MediaItems)
            {
                if (ClearGrid) Module_Grabber._Grabbed_MediaItems.Clear();
                Module_Grabber._Grabbed_MediaItems.AddRange(ImportedMediaItems);
            }

            Grid_Populate(true);
            Grid_Paginator();
        }

        private void GB_Export_Click(object sender, RoutedEventArgs e)
        {
            if (Module_Grabber._Grabbed_MediaItems.Count > 0)
            {
                SaveFileDialog SaveFileDialogTemp = new SaveFileDialog
                {
                    Title = "Export Grid Session",
                    InitialDirectory = AppContext.BaseDirectory,
                    FileName = $"Grid_Session_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.GS",
                    DefaultExt = ".GS",
                    Filter = "Grid Session files (*.GS)|*.GS"
                };
                if (SaveFileDialogTemp.ShowDialog() == false) return;

                lock (Module_Grabber._Grabbed_MediaItems)
                {
                    using StreamWriter StreamWriterTemp = File.CreateText(SaveFileDialogTemp.FileName);
                    Newtonsoft.Json.JsonSerializer JsonSerializerTemp = new JsonSerializer() { NullValueHandling = NullValueHandling.Ignore };
                    JsonSerializerTemp.Serialize(StreamWriterTemp, Module_Grabber._Grabbed_MediaItems);
                }
            }
        }

        #endregion

        // - - - - - - - - - - - - - - - -

        #region "Downloads"

        private void Download_DownloadFolder_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(AppSettings.Download_FolderLocation);
            Process.Start(new ProcessStartInfo
            {
                FileName = AppSettings.Download_FolderLocation,
                UseShellExecute = true
            });
        }

        private void RadionButton_DLTX_Click(object sender, RoutedEventArgs e)
        {
            RadioButton WhichRadioButton = (RadioButton)sender;
            if (WhichRadioButton.IsChecked == true)
            {
                ushort NewValue = ushort.Parse(WhichRadioButton.Content.ToString());
                AppSettings.Download_ThreadsCount = NewValue;
            }

            if (AppSettings.Download_ThreadsCount != Download_DownloadVEPanel.Children.Count)
            {
                int DifferenceRequired = AppSettings.Download_ThreadsCount - Download_DownloadVEPanel.Children.Count;
                if (AppSettings.Download_ThreadsCount > Download_DownloadVEPanel.Children.Count)
                {
                    for (int i = 0; i < DifferenceRequired; i++)
                    {
                        DownloadVE DownloadVETemp = new DownloadVE();
                        lock (_DownloadVEList)
                        {
                            _DownloadVEList.Add(DownloadVETemp);
                        }
                        Download_DownloadVEPanel.Children.Add(DownloadVETemp);
                        Module_Downloader.DLThreadsWaiting++;
                    }
                }
                else
                {
                    if (DownloadQueue_CheckBox.IsChecked == true)
                    {
                        if (Module_Downloader._2Download_DownloadItems.Count == 0 && Download_DownloadVEPanel.Children.Count == Module_Downloader.DLThreadsWaiting)
                        {
                            for (int i = Download_DownloadVEPanel.Children.Count - 1; i >= 0; i--)
                            {
                                DownloadVE DownloadVETemp = (DownloadVE)Download_DownloadVEPanel.Children[i];
                                lock (_DownloadVEList)
                                {
                                    _DownloadVEList.Remove(DownloadVETemp);
                                }
                                Download_DownloadVEPanel.Children.Remove(DownloadVETemp);
                                Module_Downloader.DLThreadsWaiting--;
                                DifferenceRequired++;
                                if (DifferenceRequired == 0) break;
                            }
                        }
                    }
                    else
                    {
                        if (Download_DownloadVEPanel.Children.Count == Module_Downloader.DLThreadsWaiting)
                        {
                            for (int i = Download_DownloadVEPanel.Children.Count - 1; i >= 0; i--)
                            {
                                DownloadVE DownloadVETemp = (DownloadVE)Download_DownloadVEPanel.Children[i];
                                lock (_DownloadVEList)
                                {
                                    _DownloadVEList.Remove(DownloadVETemp);
                                }
                                Download_DownloadVEPanel.Children.Remove(DownloadVETemp);
                                Module_Downloader.DLThreadsWaiting--;
                                DifferenceRequired++;
                                if (DifferenceRequired == 0) break;
                            }
                        }
                    }
                }
            }
        }

        internal readonly List<DownloadVE> _DownloadVEList = new List<DownloadVE>();
        private void Download_DownloadVEPanel_LayoutUpdated(object sender, EventArgs e)
        {
            for (int i = 0; i < Download_DownloadVEPanel.Children.Count; i++)
            {
                ((DownloadVE)Download_DownloadVEPanel.Children[i]).IndexDisplay.Text = $"#{i + 1}";
            }
        }

        private async void DownloadQueue_JobImport_Click(object sender, RoutedEventArgs e)
        {
            DownloadQueue_JobImport.IsEnabled = false;

            OpenFileDialog OpenFileDialogTemp = new OpenFileDialog
            {
                Filter = "Text files (*.txt)|*.txt",
                Title = "Select the text file contaning the job.",
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory
            };

            if (OpenFileDialogTemp.ShowDialog() != true)
            {
                DownloadQueue_JobImport.IsEnabled = true;
                return;
            }

            string filePath = OpenFileDialogTemp.FileName;
            string fileContent = File.ReadAllText(filePath);

            string[] lineHolder = fileContent.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

            if (lineHolder.Length == 0)
            {
                MessageBox.Show(this, "Selected file is empty.", "e621 ReBot - Job Import", MessageBoxButton.OK, MessageBoxImage.Error);
                DownloadQueue_JobImport.IsEnabled = true;
                return;
            }

            //verify file first
            foreach (string line in lineHolder)
            {
                if (line.Contains('"'))
                {
                    int lastQuoteEnd = line.LastIndexOf('"');
                    int lastQuoteStart = line.LastIndexOf('"', lastQuoteEnd - 1);
                    if (lastQuoteStart == -1)
                    {
                        //error
                        MessageBox.Show(this, "Job syntax for the selected file is not correct.\n\nFix quotation syntax.", "e621 ReBot - Job Import", MessageBoxButton.OK, MessageBoxImage.Error);
                        DownloadQueue_JobImport.IsEnabled = true;
                        return;
                    }

                    string[] tagHolder = line.Substring(0, lastQuoteStart).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (tagHolder.Length > 40)
                    {
                        //error
                        MessageBox.Show(this, "You can only use up to 40 tags for a single search.", "e621 ReBot - Job Import", MessageBoxButton.OK, MessageBoxImage.Error);
                        DownloadQueue_JobImport.IsEnabled = true;
                        return;
                    }
                }
                else
                {
                    //error
                    MessageBox.Show(this, "Job syntax for the selected file is not correct.\n\nQuotation is missing.\nA line should end with folder name (or blank) inside quotation.", "e621 ReBot - Job Import", MessageBoxButton.OK, MessageBoxImage.Error);
                    DownloadQueue_JobImport.IsEnabled = true;
                    return;
                }
            }

            JobImport_TextBlock.Text = $"{Module_DownloadImport._2Do_SubTasks.Count} >";
            JobImport_TextBlock.Visibility = Visibility.Visible;
            Module_DownloadImport.Import_SubJobs(lineHolder);

            DownloadQueue_JobImport.IsEnabled = true;
        }

        private void DownloadQueue_CancelAPIDL_Click(object sender, RoutedEventArgs e)
        {
            Module_DLe621.CancellationPending = true;
            DownloadQueue_CancelAPIDL.IsEnabled = false;
        }

        private void DownloadQueue_DownloadPageUp_Click(object sender, RoutedEventArgs e)
        {
            Module_Downloader.DownloadTreeViewPage -= 1;
            Module_Downloader.UpdateDownloadTreeView();
        }

        private void DownloadQueue_DownloadPageDown_Click(object sender, RoutedEventArgs e)
        {
            Module_Downloader.DownloadTreeViewPage += 1;
            Module_Downloader.UpdateDownloadTreeView();
        }

        internal ContextMenu? DownloadTreeViewContextMenuHolder;
        internal string? DownloadTreeViewContextMenuHolderTarget;
        private void DownloadTreeViewContextMenu_Opening(object sender, ContextMenuEventArgs e)
        {
            if (DownloadTreeViewContextMenuHolder != null)
            {
                DownloadTreeViewContextMenu_Closed(DownloadTreeViewContextMenuHolder, null);
            }
        }

        private void DownloadTreeViewContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            ContextMenu ContextMenuParent = (ContextMenu)sender;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;
            TreeViewItemTarget.Foreground = (SolidColorBrush)FindResource("ThemeFocus");
            DownloadTreeViewContextMenuHolder = ContextMenuParent;
            DownloadTreeViewContextMenuHolderTarget = TreeViewItemTarget.Header.ToString();
        }

        private void DownloadTreeViewContextMenu_Closed(object sender, RoutedEventArgs? e)
        {
            DownloadTreeViewContextMenuHolder = null;
            DownloadTreeViewContextMenuHolderTarget = null;
            Module_Downloader.UpdateDownloadTreeView();
        }

        private async void DownloadTreeViewContextMenu_CopyURL(object sender, RoutedEventArgs e)
        {
            MenuItem MenuItemClicked = (MenuItem)sender;
            ContextMenu ContextMenuParent = (ContextMenu)MenuItemClicked.Parent;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;

            string WebAddress = (string)TreeViewItemTarget.Header;
            if (await TryCopyToClipboardAsync(WebAddress))
            {
                return;
            }
            MessageBox.Show(this, "Clipboard is locked.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK);
        }

        private async void DownloadTreeViewContextMenu_Remove(object sender, RoutedEventArgs e)
        {
            await Task.Run(() =>
            {
                lock (Module_Downloader._2Download_DownloadItems)
                {
                    Module_Downloader._2Download_DownloadItems.RemoveURL(DownloadTreeViewContextMenuHolderTarget);
                }
            });
            Module_Downloader.UpdateDownloadTreeView();
        }

        private async void DownloadTreeViewContextMenu_RemovePage(object sender, RoutedEventArgs e)
        {
            List<string> WebAdresses = DownloadQueue_TreeView.Items.Cast<TreeViewItem>().Select(item => item.Header.ToString()).ToList();
            await Task.Run(() =>
            {
                lock (Module_Downloader._2Download_DownloadItems)
                {
                    foreach (string WebAddress in WebAdresses)
                    {
                        Module_Downloader._2Download_DownloadItems.RemoveURL(WebAddress);
                    }
                }
            });
            Module_Downloader.UpdateDownloadTreeView();
        }

        private async void DownloadTreeViewContextMenu_RemoveAll(object sender, RoutedEventArgs e)
        {
            await Task.Run(() =>
            {
                lock (Module_Downloader._2Download_DownloadItems)
                {
                    Module_Downloader._2Download_DownloadItems.Clear();
                }
            });
            Module_Downloader.UpdateDownloadTreeView();
        }

        private void TreeViewContextMenu_ExpandAll(object sender, RoutedEventArgs e)
        {
            MenuItem MenuItemClicked = (MenuItem)sender;
            ContextMenu ContextMenuParent = (ContextMenu)MenuItemClicked.Parent;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;
            Custom_TreeView? TreeViewItemParentTree;
            if (TreeViewItemTarget.Parent.GetType() == typeof(Custom_TreeView))
            {
                TreeViewItemParentTree = (Custom_TreeView?)TreeViewItemTarget.Parent;
            }
            else
            {
                TreeViewItemParentTree = (Custom_TreeView?)((TreeViewItem)TreeViewItemTarget.Parent).Parent;
            }

            foreach (TreeViewItem TreeViewItemTemp in TreeViewItemParentTree.Items)
            {
                TreeViewItemTemp.ExpandSubtree();
            }
        }

        private void TreeViewContextMenu_CollapseAll(object sender, RoutedEventArgs e)
        {
            MenuItem MenuItemClicked = (MenuItem)sender;
            ContextMenu ContextMenuParent = (ContextMenu)MenuItemClicked.Parent;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;
            Custom_TreeView? TreeViewItemParentTree;
            if (TreeViewItemTarget.Parent.GetType() == typeof(Custom_TreeView))
            {
                TreeViewItemParentTree = (Custom_TreeView?)TreeViewItemTarget.Parent;
            }
            else
            {
                TreeViewItemParentTree = (Custom_TreeView?)((TreeViewItem)TreeViewItemTarget.Parent).Parent;
            }

            foreach (TreeViewItem TreeViewItemTemp in TreeViewItemParentTree.Items)
            {
                TreeViewItemTemp.IsExpanded = false;
            }
        }

        private void RadionButton_Naminge6_Click(object sender, RoutedEventArgs e)
        {
            RadioButton WhichRadioButton = (RadioButton)sender;
            if (WhichRadioButton.IsChecked == true)
            {
                ushort NewValue = ushort.Parse(WhichRadioButton.Name.Substring(WhichRadioButton.Name.Length - 1));
                AppSettings.NamingPattern_e6 = NewValue;
            }
        }

        private void RadionButton_NamingWeb_Click(object sender, RoutedEventArgs e)
        {
            RadioButton WhichRadioButton = (RadioButton)sender;
            if (WhichRadioButton.IsChecked == true)
            {
                ushort NewValue = ushort.Parse(WhichRadioButton.Name.Substring(WhichRadioButton.Name.Length - 1));
                AppSettings.NamingPattern_Web = NewValue;
            }
        }

        private void Download_PoolWatcher_Click(object sender, RoutedEventArgs e)
        {
            new Window_PoolWatcher().ShowDialog();
        }

        private void Download_DownloadFolderLocation_Click(object sender, RoutedEventArgs e)
        {
            OpenFolderDialog OpenFolderDialogTemp = new OpenFolderDialog()
            {
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory
            };

            if (OpenFolderDialogTemp.ShowDialog() == true)
            {
                string DLFolderPath = $"{OpenFolderDialogTemp.FolderName}";
                Download_DownloadFolderLocation.ToolTip = $"Current path: {DLFolderPath}";
                AppSettings.Download_FolderLocation = DLFolderPath;
                AppSettings.SaveSettings();
            }
        }

        #endregion

        // - - - - - - - - - - - - - - - -

        #region "Jobs"

        private void Upload_CheckBox_CheckChanged(object sender, RoutedEventArgs e)
        {
            if (Module_Uploader._UploadDisableTimer.IsEnabled)
            {
                Upload_CheckBox.Checked -= Upload_CheckBox_CheckChanged;
                Upload_CheckBox.Unchecked -= Upload_CheckBox_CheckChanged;
                Upload_CheckBox.IsChecked = false;
                Upload_CheckBox.Checked += Upload_CheckBox_CheckChanged;
                Upload_CheckBox.Unchecked += Upload_CheckBox_CheckChanged;
                MessageBox.Show(this, "There is no upload credit remaining, please wait for more hourly or total credit.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                Upload_CheckBox.Content = $"Uploader{(Upload_TreeView.Items.Count > 0 ? $" ({Upload_TreeView.Items.Count})" : null)}";
            }
        }
        private async void GrabTreeViewContextMenu_CopyURL(object sender, RoutedEventArgs e)
        {
            MenuItem MenuItemClicked = (MenuItem)sender;
            ContextMenu ContextMenuParent = (ContextMenu)MenuItemClicked.Parent;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;

            string WebAddress = Encoding.UTF8.GetString(Convert.FromHexString(TreeViewItemTarget.Name.Substring(1)));
            if (await TryCopyToClipboardAsync(WebAddress))
            {
                return;
            }
            MessageBox.Show(this, "Clipboard is locked.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Error, MessageBoxResult.OK);
        }

        private async void GrabTreeViewContextMenu_Remove(object sender, RoutedEventArgs e)
        {
            MenuItem MenuItemClicked = (MenuItem)sender;
            ContextMenu ContextMenuParent = (ContextMenu)MenuItemClicked.Parent;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;

            string WebAddress = Encoding.UTF8.GetString(Convert.FromHexString(TreeViewItemTarget.Name.Substring(1)));
            if (TreeViewItemTarget.Parent.GetType() == typeof(Custom_TreeView))
            {
                if (TreeViewItemTarget.Items.Count == 0)
                {
                    await Task.Run(() =>
                    {
                        lock (Module_Grabber._GrabQueue_URLs)
                        {
                            Module_Grabber._GrabQueue_URLs.Remove(WebAddress);
                        }
                    });
                }
                else
                {
                    List<string> WebAdresses = TreeViewItemTarget.Items.Cast<TreeViewItem>().Select(item => Encoding.UTF8.GetString(Convert.FromHexString(item.Name.Substring(1)))).ToList();
                    await Task.Run(() =>
                    {
                        lock (Module_Grabber._GrabQueue_URLs)
                        {
                            foreach (string WebAddress in WebAdresses)
                            {
                                Module_Grabber._GrabQueue_URLs.Remove(WebAddress);
                            }
                        }
                    });
                }
                Grab_TreeView.Items.Remove(TreeViewItemTarget);
            }
            else //Children Nodes
            {
                TreeViewItem TreeViewItemParent = (TreeViewItem)TreeViewItemTarget.Parent;
                if (TreeViewItemParent.Items.Count == 1)
                {
                    Grab_TreeView.Items.Remove(TreeViewItemParent);
                }
                else
                {
                    TreeViewItemParent.Items.Remove(TreeViewItemTarget);
                    TreeViewItemParent.ToolTip = $"Pages left to grab: {TreeViewItemParent.Items.Count}";
                }

                Task.Run(() =>
                {
                    lock (Module_Grabber._GrabQueue_URLs)
                    {
                        Module_Grabber._GrabQueue_URLs.Remove(WebAddress);
                    }
                });
            }
        }

        private void GrabTreeViewContextMenu_RemoveAll(object sender, RoutedEventArgs e)
        {
            Task.Run(() =>
            {
                lock (Module_Grabber._GrabQueue_URLs)
                {
                    Module_Grabber._GrabQueue_URLs.Clear();
                }
            });
            Grab_TreeView.Items.Clear();
        }

        private void UploadTreeViewContextMenu_Remove(object sender, RoutedEventArgs e)
        {
            MenuItem MenuItemClicked = (MenuItem)sender;
            ContextMenu ContextMenuParent = (ContextMenu)MenuItemClicked.Parent;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;

            lock (Module_Uploader._2Upload_MediaItems)
            {
                Module_Uploader._2Upload_MediaItems.RemoveURL(TreeViewItemTarget.Header.ToString());
            }
            Upload_TreeView.Items.Remove(TreeViewItemTarget);
            Upload_CheckBox.Content = $"Uploader{(Upload_TreeView.Items.Count > 0 ? $" ({Upload_TreeView.Items.Count})" : null)}";
        }

        private void UploadTreeViewContextMenu_RemoveAll(object sender, RoutedEventArgs e)
        {
            lock (Module_Uploader._2Upload_MediaItems)
            {
                Module_Uploader._2Upload_MediaItems.Clear();
            }
            Upload_TreeView.Items.Clear();
            Upload_CheckBox.Content = $"Uploader{(Upload_TreeView.Items.Count > 0 ? $" ({Upload_TreeView.Items.Count})" : null)}";
        }

        private void Upload_ReverseUploadQueue_Click(object sender, RoutedEventArgs e)
        {
            if (Upload_CheckBox.IsChecked == true | Module_Uploader.Upload_BGW.IsBusy)
            {
                MessageBox.Show(this, "Upload queue and API should be stopped before attempting to reverse the order.", "e621 ReBot Upload", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            Module_Uploader.ReverseUploadTreeView();
        }

        private void RetryTreeViewContextMenu_Retry(object sender, RoutedEventArgs e)
        {
            MenuItem MenuItemClicked = (MenuItem)sender;
            ContextMenu ContextMenuParent = (ContextMenu)MenuItemClicked.Parent;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;
            MediaItem MediaItemTarget = (MediaItem)TreeViewItemTarget.Tag;

            Module_RetryQueue.MoveItem2UploadQueue(MediaItemTarget);
            Retry_TreeView.Items.Remove(TreeViewItemTarget);
            Retry_TextBlock.Text = $"Retry Queue{(Retry_TreeView.Items.Count > 0 ? $" ({Retry_TreeView.Items.Count})" : null)}";
        }

        private void RetryTreeViewContextMenu_Remove(object sender, RoutedEventArgs e)
        {
            MenuItem MenuItemClicked = (MenuItem)sender;
            ContextMenu ContextMenuParent = (ContextMenu)MenuItemClicked.Parent;
            TreeViewItem TreeViewItemTarget = (TreeViewItem)ContextMenuParent.PlacementTarget;

            lock (Module_RetryQueue._2Retry_MediaItems)
            {
                Module_RetryQueue._2Retry_MediaItems.RemoveURL(TreeViewItemTarget.Header.ToString());
            }
            Retry_TreeView.Items.Remove(TreeViewItemTarget);
            Retry_TextBlock.Text = $"Retry Queue{(Retry_TreeView.Items.Count > 0 ? $" ({Retry_TreeView.Items.Count})" : null)}";
        }

        private void RetryTreeViewContextMenu_RemoveAll(object sender, RoutedEventArgs e)
        {
            lock (Module_RetryQueue._2Retry_MediaItems)
            {
                Module_RetryQueue._2Retry_MediaItems.Clear();
            }
            Retry_TreeView.Items.Clear();
            Retry_TextBlock.Text = $"Retry Queue{(Retry_TreeView.Items.Count > 0 ? $" ({Retry_TreeView.Items.Count})" : null)}";
        }

        private readonly string[] ValidExtensions = { ".mp4", ".swf" };
        private void DragDropConver_Label_DragEnter(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void DragDropConver_Label_Drop(object sender, DragEventArgs e)
        {
            List<string> FileDropList = new List<string>();

            string[] DropList = (string[])e.Data.GetData(DataFormats.FileDrop, false);
            foreach (string FilePath in DropList)
            {
                if (ValidExtensions.Any(ext => FilePath.EndsWith(ext, StringComparison.OrdinalIgnoreCase)))
                {
                    FileDropList.Add(FilePath);
                }
            }

            switch (FileDropList.Count)
            {
                case 0:
                    {
                        MessageBox.Show("No supported video files detected.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Information);
                        break;
                    }

                case 1:
                    {
                        Module_FFMpeg.DragDropConvert(FileDropList[0]);
                        break;
                    }

                default:
                    {
                        MessageBox.Show("Can only convert one video at a time.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Information);
                        break;
                    }
            }
        }

        #endregion

        // - - - - - - - - - - - - - - - -

        #region "Settings"

        private void SB_APIKey_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(AppSettings.APIKey))
            {
                if (string.IsNullOrEmpty(AppSettings.UserName))
                {
                    MessageBox.Show(this, "I still don't know your name so you will have to introduce yourself first.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Information);
                    AppSettings.FirstRun = true;
                    ReBot_Menu_ListBox.SelectedIndex = 1;
                    ListBoxItem_Browser_PreviewMouseLeftButtonDown(null, null);
                }
                else
                {
                    if (Window_APIKey._RefHolder == null)
                    {
                        Window_APIKey Window_APIKeyTemp = new Window_APIKey();
                        Window_APIKeyTemp.Show();
                    }
                }
            }
            else
            {
                if (MessageBox.Show(this, "Are you sure you want to remove the API key?", "e621 ReBot", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    AppSettings.APIKey = null;
                    AppSettings.SaveSettings();
                    SB_APIKey.Content = "Add API key";
                    Module_e621APIController.ToggleStatus();
                    //BU_CancelAPIDL_Click(null, null);
                    MessageBox.Show(this, "Some functions will remain disabled until you add the API key again.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        private void RadionButton_UI_Click(object sender, RoutedEventArgs e)
        {
            RadioButton WhichRadioButton = (RadioButton)sender;
            if (WhichRadioButton.IsChecked == true)
            {
                ushort NewValue = ushort.Parse(WhichRadioButton.Content.ToString());
                AppSettings.Update_Interval = NewValue;
            }
        }

        // - - -

        private void SettingsCheckBox_BigMode_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.BigMode = ((CheckBox)sender).IsChecked ?? false;
        }

        private void SettingsCheckBox_BrowserClearCache_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.Browser_ClearCache = ((CheckBox)sender).IsChecked ?? false;
        }

        private void SettingsCheckBox_MediaSaveManualInferiorRecord_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.MediaSaveManualInferiorRecord = ((CheckBox)sender).IsChecked ?? false;
        }

        private void SettingsCheckBox_SingleInstanceApp_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.SingleInstance = ((CheckBox)sender).IsChecked ?? false;
            AppSettings.SaveSettings();

            ReBot_Title.Text = $"{ReBot_Title.Tag}{((!AppSettings.SingleInstance && App.AppMutex != null) ? " [Primary]" : null)}";
        }

        // - - -

        private void SettingsCheckBox_GridSaveSession_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.Grid_SaveSession = ((CheckBox)sender).IsChecked ?? false;
        }

        private void SettingsCheckBox_GridAltClear_DoubleClick_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.GridAltClear_DoubleClick = ((CheckBox)sender).IsChecked ?? false;
        }

        private void SettingsCheckBox_GridAltClear_Confirmation_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.GridAltClear_Confirmation = ((CheckBox)sender).IsChecked ?? false;
        }

        // - - -

        private void SettingsCheckBox_DownloadSaveTags_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.Download_SaveTags = ((CheckBox)sender).IsChecked ?? false;
        }

        private void SettingsCheckBox_DownloadSave2ArtistsFolder_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.Download_Save2ArtistsFolder = ((CheckBox)sender).IsChecked ?? false;
        }

        private void SettingsCheckBox_DownloadSkipSameFileNames_Click(object sender, RoutedEventArgs e)
        {
            bool NewState = ((CheckBox)sender).IsChecked ?? false;

            if (NewState && ((string)SettingsCheckBox_DownloadSkipSameFileNames.Content).Contains("Scanning")) return;

            SkipSameFilesWork(NewState);
        }

        private async void SkipSameFilesWork(bool statepass, bool skipmsgbox = false)
        {
            AppSettings.Download_SkipSameFileNames = statepass;
            SettingsCheckBox_DownloadCreateBlankFiles.IsEnabled = statepass;
            if (statepass)
            {

                if (!skipmsgbox) MessageBox.Show("Scanning the disk for files may take a while if there are lots of them.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Information);
                string CheckBoxText = (string)SettingsCheckBox_DownloadSkipSameFileNames.Content;
                SettingsCheckBox_DownloadSkipSameFileNames.Content = "Scanning...";
                bool CurrentDownloadStatus = DownloadQueue_CheckBox.IsChecked ?? false;
                DownloadQueue_CheckBox.IsChecked = false;
                await Task.Run(() =>
                {
                    try
                    {
                        if (Module_Downloader.SkipFileNamesList == null)
                        {
                            Module_Downloader.SkipFileNamesList = new HashSet<string>(Directory.EnumerateFiles(AppSettings.Download_FolderLocation, "*", SearchOption.AllDirectories).Select(file => Path.GetFileNameWithoutExtension(file)));
                        }
                        else
                        {
                            Module_Downloader.SkipFileNamesList.UnionWith(Directory.EnumerateFiles(AppSettings.Download_FolderLocation, "*", SearchOption.AllDirectories).Select(file => Path.GetFileNameWithoutExtension(file)));
                        }
                    }
                    catch (Exception ex)
                    {
                        // Log the exception
                    }
                });
                SettingsCheckBox_DownloadSkipSameFileNames.Content = CheckBoxText;
                DownloadQueue_CheckBox.IsChecked = CurrentDownloadStatus;
                if (!skipmsgbox) MessageBox.Show("File scan done!", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                SettingsCheckBox_DownloadCreateBlankFiles.IsChecked = false;
            }
        }

        private void SettingsCheckBox_DownloadCreateBlankFiles_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.Download_CreateBlankFiles = ((CheckBox)sender).IsChecked ?? false;
        }

        // - - -

        private void SettingsCheckBox_IgnoreErrors_Click(object sender, RoutedEventArgs e)
        {
            AppSettings.Download_IgnoreErrors = ((CheckBox)sender).IsChecked ?? false;
        }

        private void SettingsButton_Blacklist_Click(object sender, RoutedEventArgs e)
        {
            new Window_Blacklist().ShowDialog();
        }

        private void ColorBox_KeyDown(object sender, KeyEventArgs e)
        {
            TextBox WhichColorBox = (TextBox)sender;
            switch (e.Key)
            {
                case Key.Enter:
                    {
                        if (WhichColorBox.Text.Length == 6)
                        {
                            byte R = Convert.ToByte(WhichColorBox.Text.Substring(0, 2), 16);
                            byte G = Convert.ToByte(WhichColorBox.Text.Substring(2, 2), 16);
                            byte B = Convert.ToByte(WhichColorBox.Text.Substring(4, 2), 16);
                            SolidColorBrush SolidColorBrushTemp = new SolidColorBrush(Color.FromRgb(R, G, B));
                            switch (ushort.Parse(WhichColorBox.Tag.ToString()))
                            {
                                case 0:
                                    {
                                        Application.Current.Resources["ThemeBackground"] = SolidColorBrushTemp;
                                        break;
                                    }
                                case 1:
                                    {
                                        Application.Current.Resources["ThemeForeground"] = SolidColorBrushTemp;
                                        break;
                                    }
                                case 2:
                                    {
                                        Application.Current.Resources["ThemeFocus"] = SolidColorBrushTemp;
                                        break;
                                    }
                            }
                            Keyboard.ClearFocus();
                        }
                        //MessageBox.Show(this, "That is not a valid color code.", "e621 ReBot", MessageBoxButton.OK, MessageBoxImage.Error);
                        break;
                    }

                case Key.Escape:
                    {
                        break;
                    }

                case Key.Space:
                    {
                        e.Handled = true;
                        break;
                    }
            }
        }

        [GeneratedRegex(@"^[a-fA-F0-9]+$")]
        private static partial Regex ColorBoxRegex();
        private void ColorBox_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !ColorBoxRegex().IsMatch(e.Text);
        }

        private void ResetTheme_Button_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Resources["ThemeBackground"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#012E56")); //#FF012E56
            Application.Current.Resources["ThemeForeground"] = Brushes.LightSteelBlue;
            Application.Current.Resources["ThemeFocus"] = Brushes.Orange;
        }

        private void SettingsButton_DLSuggestions_Click(object sender, RoutedEventArgs e)
        {
            SettingsButton_DLSuggestions.IsEnabled = false;
            Task.Run(() => Module_e621Data.DLSuggestions());
        }

        #endregion

        // - - - - - - - - - - - - - - - -
    }
}