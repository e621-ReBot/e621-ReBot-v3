using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace e621_ReBot_v3.CustomControls
{
    public partial class Custom_SuggestBox : Popup
    {
        private readonly record struct TagEntry(string BaseTag, string[]? Aliases);
        private readonly record struct PoolEntry(string Id, string Title);
        private readonly List<TagEntry> TagCollection = new List<TagEntry>();
        private readonly List<PoolEntry> PoolCollection = new List<PoolEntry>();

        public Custom_SuggestBox()
        {
            InitializeComponent();
            LoadSuggestionBox();
            SuggestionTimer.Tick += SuggestionTimer_Tick;
            ClickInputDelay.Tick += ClickInputDelay_Tick;
        }

        private bool DuplicatesDisabled = false;
        internal void SetTextBoxTarget(TextBox TextBoxRef, bool DisableDuplicates = false)
        {
            _TextBoxRef = TextBoxRef;
            DuplicatesDisabled = DisableDuplicates;
            TextBoxRef.GotFocus += TextBoxRef_GotFocus;
            TextBoxRef.PreviewKeyDown += TextBoxRef_PreviewKeyDown;
            TextBoxRef.PreviewMouseWheel += TextBoxRef_PreviewMouseWheel;
            Window.GetWindow(TextBoxRef).LostFocus += TextBoxRefWindow_LostFocus;
            Window.GetWindow(TextBoxRef).Closing += TextBoxRefWindow_Closing;
        }

        internal void RemoveTextBoxTarget(TextBox TextBoxRef)
        {
            TextBoxRef.GotFocus -= TextBoxRef_GotFocus;
            TextBoxRef.PreviewKeyDown -= TextBoxRef_PreviewKeyDown;
            TextBoxRef.PreviewMouseWheel -= TextBoxRef_PreviewMouseWheel;
            Window.GetWindow(TextBoxRef).LostFocus -= TextBoxRefWindow_LostFocus;
            Window.GetWindow(TextBoxRef).Closing -= TextBoxRefWindow_Closing;
            _TextBoxRef = null;
        }

        private void TextBoxRef_GotFocus(object sender, RoutedEventArgs e)
        {
            _TextBoxRef = (TextBox?)sender;
        }

        private void TextBoxRef_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            SuggestionTimer.Stop();
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            {
                switch (e.Key)
                {
                    case Key.A: //Don't pop up on select all
                    case Key.C: //Don't pop up on copy
                    case Key.V: //Don't pop up on paste
                    case Key.X: //Don't pop up on cut
                        {
                            IsOpen = false;
                            return;
                        }
                }
            }

            switch (e.Key)
            {
                case Key.Down:
                    {
                        if (IsOpen)
                        {
                            SelectListItem(1);
                            e.Handled = true;
                        }
                        break;
                    }
                case Key.Up:
                    {
                        if (IsOpen)
                        {
                            SelectListItem(-1);
                            e.Handled = true;
                        }
                        break;
                    }
                case Key.PageDown:
                    {
                        if (IsOpen)
                        {
                            SelectListItem(MaxItemCount);
                            e.Handled = true;
                        }
                        break;
                    }
                case Key.PageUp:
                    {
                        if (IsOpen)
                        {
                            SelectListItem(MaxItemCount * (-1));
                            e.Handled = true;
                        }
                        break;
                    }
                case Key.Space:
                    {
                        if (IsOpen)
                        {
                            IsOpen = false;
                        }
                        break;
                    }
                case Key.Enter:
                case Key.Tab:
                    {
                        if (IsOpen)
                        {
                            InputSuggestion();
                            e.Handled = true;
                        }
                        break;
                    }
                case Key.Escape:
                    {
                        if (IsOpen)
                        {
                            IsOpen = false;
                            e.Handled = true;
                        }
                        break;
                    }
                case Key.CapsLock:
                case Key.LeftShift:
                case Key.RightShift:
                case Key.LeftCtrl:
                case Key.RightCtrl:
                case Key.LeftAlt:
                case Key.RightAlt:
                case Key.LWin:
                case Key.RWin:
                case Key.F1:
                case Key.F2:
                case Key.F3:
                case Key.F4:
                case Key.F5:
                case Key.F6:
                case Key.F7:
                case Key.F8:
                case Key.F9:
                case Key.F10:
                case Key.F11:
                case Key.F12:
                case Key.Print:
                case Key.PrintScreen:
                case Key.Scroll:
                case Key.Pause:
                case Key.Insert:
                case Key.Delete:
                case Key.Home:
                case Key.End:
                    {
                        //e.Handled = true;
                        break;
                    }
                default:
                    {
                        SuggestionTimer.Start();
                        break;
                    }
            }
        }

        private void TextBoxRef_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (IsOpen)
            {
                _TextBoxRef = (TextBox)sender;
                SelectListItem((short)(e.Delta < 0 ? 1 : -1));
            }
        }

        private void TextBoxRefWindow_LostFocus(object sender, RoutedEventArgs e)
        {
            IsOpen = false;
        }

        private void TextBoxRefWindow_Closing(object? sender, CancelEventArgs e)
        {
            RemoveTextBoxTarget(_TextBoxRef);
        }

        // - - - - - - - - - - - - - - - -

        private const ushort MaxItemCount = 14;
        internal void LoadSuggestionBox()
        {
            TagCollection.Clear();
            PoolCollection.Clear();
            SuggestBox.Items.Clear();

            for (int i = 0; i < MaxItemCount; i++)
            {
                SuggestBox.Items.Add(new ListBoxItem() { Cursor = Cursors.Hand });
            }

            if (File.Exists("tags.txt"))
            {
                foreach (string stringTemp in File.ReadAllText("tags.txt").Split('✄', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (stringTemp.Contains(','))
                    {
                        List<string> ListOfTags = stringTemp.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
                        string ActualTag = ListOfTags[0];
                        ListOfTags.RemoveAt(0);
                        TagCollection.Add(new TagEntry(ActualTag, ListOfTags.ToArray()));
                    }
                    else
                    {
                        TagCollection.Add(new TagEntry(stringTemp, null));
                    }
                }
            }
            if (File.Exists("pools.txt"))
            {
                string[] ListOfPools = File.ReadAllText("pools.txt").Split('✄', StringSplitOptions.RemoveEmptyEntries);
                foreach (string PoolData in ListOfPools)
                {
                    string[] DataSplitter = PoolData.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    if (DataSplitter.Length != 2) continue; //An issue here maybe?
                    PoolCollection.Add(new PoolEntry(DataSplitter[0], DataSplitter[1]));
                }
            }

            BuildTagSearchIndex();
        }

        internal readonly DispatcherTimer SuggestionTimer = new DispatcherTimer() { Interval = TimeSpan.FromMilliseconds(100) };
        private void SuggestionTimer_Tick(object? sender, EventArgs e)
        {
            SuggestionTimer.Stop();
            Check4Suggestions();
        }

        internal void Check4Suggestions()
        {
            if (_TextBoxRef == null) return;

            string TextBoxText = _TextBoxRef.Text;
            int CursorLocation = _TextBoxRef.SelectionStart;

            if (_TextBoxRef.Text.Length < 2)
            {
                IsOpen = false;
                return;
            }

            WordStartIndex = CursorLocation;
            while (WordStartIndex > 0 && !char.IsWhiteSpace(TextBoxText[WordStartIndex - 1]))
            {
                WordStartIndex--;
            }

            WordEndIndex = CursorLocation;
            while (WordEndIndex < TextBoxText.Length && !char.IsWhiteSpace(TextBoxText[WordEndIndex]))
            {
                WordEndIndex++;
            }

            string Word4Suggest = TextBoxText[WordStartIndex..WordEndIndex];
            if (Word4Suggest.Length < 2)
            {
                IsOpen = false;
                return;
            }

            //if (TagCollection == null || TagCollection.Count== 0) return;
            //if (PoolCollection == null || PoolCollection.Count == 0) return;
            PlacementTarget = _TextBoxRef;
            PlacementRectangle = _TextBoxRef.GetRectFromCharacterIndex(WordStartIndex, true);

            BuildSuggestionList(Word4Suggest);
        }

        private readonly Brush AltModeBrush = new SolidColorBrush(Colors.Lavender);
        internal bool PoolMode = false;
        private readonly record struct SuggestionEntry(string BaseTag, string AltValue, int Distance = 0);
        private readonly List<SuggestionEntry> SuggestionResultList = new List<SuggestionEntry>();
        [GeneratedRegex(@"(pool:|#)(\d+)")]
        private static partial Regex PoolRegex();
        internal void BuildSuggestionList(string Word4Suggest)
        {
            SuggestionResultList.Clear();

            int ResultSelectIndex = -1;
            if (PoolMode)
            {
                Match RegexMatcher = PoolRegex().Match(Word4Suggest);
                foreach (PoolEntry PoolData in PoolCollection)
                {
                    if (RegexMatcher.Success)
                    {
                        if (PoolData.Id.Contains(RegexMatcher.Groups[2].Value, StringComparison.OrdinalIgnoreCase))
                        {
                            SuggestionResultList.Add(new SuggestionEntry($"#{PoolData.Id}", PoolData.Title));
                        }
                    }
                    else
                    {
                        if (PoolData.Title.Contains(Word4Suggest, StringComparison.OrdinalIgnoreCase))
                        {
                            SuggestionResultList.Add(new SuggestionEntry($"#{PoolData.Id}", PoolData.Title));
                        }
                    }
                }
            }
            else
            {
                foreach (TagEntry TagData in TagCollection)
                {
                    //Add Base Tags
                    if (TagData.BaseTag.StartsWith(Word4Suggest, StringComparison.OrdinalIgnoreCase))
                    {
                        SuggestionResultList.Add(new SuggestionEntry(TagData.BaseTag, string.Empty));
                        continue;
                    }

                    if (TagData.Aliases == null) continue;

                    //Add Aliases
                    foreach (string AlternateValue in TagData.Aliases)
                    {
                        if (AlternateValue.StartsWith(Word4Suggest, StringComparison.OrdinalIgnoreCase))
                        {
                            SuggestionResultList.Add(new SuggestionEntry(TagData.BaseTag, AlternateValue));
                        }
                    }
                }
            }

            if (SuggestionResultList.Count == 0) //Alternate fuzzy search mode for similar rather than exact tags
            {
                if (PoolMode)
                {
                    IsOpen = false;
                    return;
                }

                SearchSimilarTags(Word4Suggest);

                if (SuggestionResultList.Count == 0)
                {
                    IsOpen = false;
                    return;
                }

                SuggestBox.Background = AltModeBrush;
            }
            else
            {
                SuggestBox.Background = SystemColors.WindowBrush;
            }

            if (DuplicatesDisabled)
            {
                List<string> TextBoxRefList = new List<string>(_TextBoxRef.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)); //Use list, need the duplicates
                TextBoxRefList.Remove(Word4Suggest); //remove current word
                SuggestionResultList.RemoveAll(e => TextBoxRefList.Contains(e.BaseTag));

                if (SuggestionResultList.Count == 0)
                {
                    IsOpen = false;
                    return;
                }
            }

            for (int i = 0; i < SuggestionResultList.Count; i++)
            {
                string KeyMatch = SuggestionResultList[i].BaseTag;
                string ValueMatch = SuggestionResultList[i].AltValue;
                if (PoolMode)
                {
                    KeyMatch = KeyMatch.Substring(1);
                    if (KeyMatch.Equals(Word4Suggest) //12345
                    || $"#{KeyMatch}".Equals(Word4Suggest) //#12345
                    || $"pool:{KeyMatch}".Equals(Word4Suggest) //pool:12345
                    || ValueMatch.Equals(Word4Suggest))
                    {
                        ResultSelectIndex = i;
                        break;
                    }
                }
                else
                {
                    if (KeyMatch.Equals(Word4Suggest) || ValueMatch.Equals(Word4Suggest))
                    {
                        ResultSelectIndex = i;
                        break;
                    }
                }
            }

            ScrollSelectIndexTracker = Math.Max(0, ResultSelectIndex);
            SuggestScrollBar.Visibility = SuggestionResultList.Count > MaxItemCount ? Visibility.Visible : Visibility.Collapsed;
            SuggestScrollBar.Maximum = SuggestionResultList.Count - 1;
            SuggestScrollBar.Value = ScrollSelectIndexTracker;

            int MaxVisibleControls = Math.Min(MaxItemCount, SuggestionResultList.Count) - 1;
            for (int i = 0; i < SuggestBox.Items.Count; i++)
            {
                if (i <= MaxVisibleControls)
                {
                    ((ListBoxItem)SuggestBox.Items[i]).Visibility = Visibility.Visible;
                }
                else
                {
                    ((ListBoxItem)SuggestBox.Items[i]).Visibility = Visibility.Collapsed;
                    ((ListBoxItem)SuggestBox.Items[i]).Content = null;
                }
            }
            VisibleItemCount = MaxVisibleControls + 1;
            ScrollIndexEnd = Math.Max(MaxVisibleControls, Math.Min(ScrollSelectIndexTracker + MaxVisibleControls, SuggestionResultList.Count - 1));
            ScrollIndexStart = Math.Max(0, Math.Min(ScrollSelectIndexTracker, ScrollIndexEnd - MaxVisibleControls));
            UpdateSuggestionDisplay();
            IsOpen = true;
        }

        private const int MaxEditDistance = 2;
        private void SearchSimilarTags(string search)
        {
            HashSet<TagEntry> matchedBaseTags = new();

            // Check base tags first
            for (int length = Math.Max(0, search.Length - MaxEditDistance); length <= search.Length + MaxEditDistance; length++)
            {
                if (!TagSearchIndex.TryGetValue(length, out var entries))
                    continue;

                foreach (var entry in entries)
                {
                    if (entry.IsAlias || matchedBaseTags.Contains(entry.Tag))
                        continue;

                    if (IsSimilar(search, entry.Value))
                    {
                        SuggestionResultList.Add(new SuggestionEntry(entry.Tag.BaseTag, string.Empty));
                        matchedBaseTags.Add(entry.Tag);
                    }
                }
            }

            // Check aliases only for unmatched base tags
            for (int length = Math.Max(0, search.Length - MaxEditDistance); length <= search.Length + MaxEditDistance; length++)
            {
                if (!TagSearchIndex.TryGetValue(length, out var entries))
                    continue;

                foreach (var entry in entries)
                {
                    if (!entry.IsAlias || matchedBaseTags.Contains(entry.Tag))
                        continue;

                    if (IsSimilar(search, entry.Value))
                    {
                        SuggestionResultList.Add(new SuggestionEntry(entry.Tag.BaseTag, entry.Value));
                    }
                }
            }

            //Sort by most similar
            List<SuggestionEntry> sorted = SuggestionResultList.Select(x => new
            {
                Entry = x,
                Distance = LevenshteinDistance(
                        search,
                        string.IsNullOrEmpty(x.AltValue) ? x.BaseTag : x.AltValue)
            }).OrderBy(x => x.Distance).Select(x => x.Entry).ToList();

            SuggestionResultList.Clear();
            SuggestionResultList.AddRange(sorted);
        }
        private static int LevenshteinDistance(string source, string target)
        {
            int n = source.Length;
            int m = target.Length;

            if (Math.Abs(n - m) > MaxEditDistance)
                return MaxEditDistance + 1;

            int[] previous = new int[m + 1];
            int[] current = new int[m + 1];

            for (int j = 0; j <= m; j++)
                previous[j] = j;

            for (int i = 1; i <= n; i++)
            {
                Array.Fill(current, MaxEditDistance + 1);

                if (i <= MaxEditDistance)
                    current[0] = i;

                int start = Math.Max(1, i - MaxEditDistance);
                int end = Math.Min(m, i + MaxEditDistance);
                int rowMinimum = MaxEditDistance + 1;

                for (int j = start; j <= end; j++)
                {
                    int cost = char.ToUpperInvariant(source[i - 1]) == char.ToUpperInvariant(target[j - 1]) ? 0 : 1;

                    current[j] = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + cost);

                    rowMinimum = Math.Min(rowMinimum, current[j]);
                }

                if (rowMinimum > MaxEditDistance)
                    return MaxEditDistance + 1;

                (previous, current) = (current, previous);
            }

            return previous[m];
        }

        private static bool IsSimilar(string search, string candidate)
        {
            return LevenshteinDistance(search, candidate) <= MaxEditDistance;
        }

        private readonly Dictionary<int, List<(TagEntry Tag, string Value, bool IsAlias)>> TagSearchIndex = new();
        private void BuildTagSearchIndex()
        {
            TagSearchIndex.Clear();

            void AddEntry(TagEntry tag, string value, bool isAlias)
            {
                if (!TagSearchIndex.TryGetValue(value.Length, out var entries))
                {
                    entries = new List<(TagEntry, string, bool)>();
                    TagSearchIndex.Add(value.Length, entries);
                }

                entries.Add((tag, value, isAlias));
            }

            foreach (TagEntry tag in TagCollection)
            {
                AddEntry(tag, tag.BaseTag, false);

                if (tag.Aliases == null)
                    continue;

                foreach (string alias in tag.Aliases)
                    AddEntry(tag, alias, true);
            }
        }



        private int ScrollIndexStart = 0;
        private int ScrollIndexEnd = 0;
        private int ScrollSelectIndexTracker = 0;
        private int VisibleItemCount = 0;
        private void UpdateSuggestionDisplay()
        {
            ListBoxItem ListBoxItemTemp;
            for (int i = ScrollIndexStart; i < ScrollIndexStart + VisibleItemCount; i++)
            {
                ListBoxItemTemp = (ListBoxItem)SuggestBox.Items[i - ScrollIndexStart];
                ListBoxItemTemp.Content = SuggestionResultList[i].BaseTag;
                ListBoxItemTemp.Tag = SuggestionResultList[i].AltValue;
            }
            if (VisibleItemCount == 1)
            {
                ListBoxItemTemp = (ListBoxItem)SuggestBox.Items[0];
            }
            else
            {
                ListBoxItemTemp = (ListBoxItem)SuggestBox.Items[ScrollSelectIndexTracker - ScrollIndexStart];
            }
            ListBoxItemTemp.IsSelected = true;
            //Debug.WriteLine($"V: {ScrollSelectIndexTracker}, S:{ScrollIndexStart}, E:{ScrollIndexEnd}");
        }

        internal void SelectListItem(int IndexChange)
        {
            ScrollSelectIndexTracker = Math.Clamp(ScrollSelectIndexTracker + IndexChange, 0, SuggestionResultList.Count - 1);
            if (ScrollSelectIndexTracker > ScrollIndexEnd || ScrollSelectIndexTracker < ScrollIndexStart)
            {
                ScrollIndexStart = Math.Clamp(ScrollIndexStart + IndexChange, 0, SuggestionResultList.Count - VisibleItemCount);
                ScrollIndexEnd = Math.Clamp(ScrollIndexEnd + IndexChange, VisibleItemCount - 1, SuggestionResultList.Count - 1);
            }
            SuggestScrollBar.Value = ScrollSelectIndexTracker;
            //Debug.WriteLine($"V: {SIndexTracker}, S:{SIndexStart}, E:{SIndexEnd}");
            UpdateSuggestionDisplay();
        }

        private int WordStartIndex = 0;
        private int WordEndIndex = 0;
        private TextBox? _TextBoxRef;
        internal void InputSuggestion()
        {
            IsOpen = false;
            _TextBoxRef.Text = _TextBoxRef.Text.Remove(WordStartIndex, WordEndIndex - WordStartIndex);
            string InsertString = $"{((ListBoxItem)SuggestBox.SelectedItem).Content} ";
            if (PoolMode && InsertString.StartsWith("#")) InsertString = $"pool:{InsertString.Substring(1)}";
            _TextBoxRef.Text = _TextBoxRef.Text.Insert(WordStartIndex, InsertString);
            _TextBoxRef.Focus();
            _TextBoxRef.SelectionStart = _TextBoxRef.Text.Length;
        }

        private bool ItemClicked = false;
        private void ListBoxItemPanel_MouseDown(object sender, MouseButtonEventArgs e)
        {
            ItemClicked = true;
            ClickInputDelay.Start();
        }

        internal readonly DispatcherTimer ClickInputDelay = new DispatcherTimer() { Interval = TimeSpan.FromMilliseconds(50) };
        private void ClickInputDelay_Tick(object? sender, EventArgs e)
        {
            ClickInputDelay.Stop();
            InputSuggestion();
        }

        private void SuggestBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ItemClicked)
            {
                ClickInputDelay.Stop();
                ItemClicked = false;
                InputSuggestion();
            }
        }

        private void SuggestBox_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            SelectListItem((short)(e.Delta < 0 ? 1 : -1));
        }

        private void SuggestBox_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!SuggestBox.IsKeyboardFocusWithin) IsOpen = false;
        }
    }
}