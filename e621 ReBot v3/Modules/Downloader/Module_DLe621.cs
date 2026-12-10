using HtmlAgilityPack;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace e621_ReBot_v3.Modules.Downloader
{
    internal static class Module_DLe621
    {
        internal static string? SpecialSaveFolder;
        internal static bool CancellationPending = false;

        internal static async Task GrabMediaLinks(string WebAddress)
        {
            HtmlDocument HtmlDocumentTemp = new HtmlDocument();
            HtmlDocumentTemp.LoadHtml(Module_CefSharp.BrowserHTMLSource);
            string[] URLParts = WebAddress.Split('/', StringSplitOptions.RemoveEmptyEntries);

            HtmlNode PageNode = HtmlDocumentTemp.DocumentNode.SelectSingleNode(".//div[@id='page']");
            HtmlNode BottomMenuHolder = PageNode.SelectSingleNode(".//nav[@class='pagination numbered']");
            int PageCount = 1;
            int CurrentPage = 1;

            if (BottomMenuHolder != null)
            {
                PageCount = int.Parse(BottomMenuHolder.Attributes["data-total"].Value);
                CurrentPage = int.Parse(BottomMenuHolder.Attributes["data-current"].Value);
            }

            string? Post_MediaURL;
            string? Post_ID;
            string? Post_ThumbURL;
            string? Post_MediaFormat;
            string? Post_Tags;
            uint? Download_Size;

            switch (URLParts[2])
            {
                case string Posts when Posts.StartsWith("posts"):
                    {

                        if (BottomMenuHolder == null) //(URLParts.Length > 3 && URLParts[3] != null && URLParts[3].All(char.IsDigit)) //single
                        {
                            Post_MediaURL = PageNode.SelectSingleNode(".//section[@id='image-container']").Attributes["data-file-url"].Value;
                            if (Module_Downloader.CheckDownloadQueue4Duplicate(Post_MediaURL)) return;

                            Post_ID = WebAddress;
                            if (Post_ID.Contains('?')) Post_ID = Post_ID.Substring(0, Post_ID.IndexOf('?'));
                            Post_ID = Post_ID.Substring(Post_ID.LastIndexOf('/') + 1);
                            Post_ThumbURL = PageNode.SelectSingleNode(".//section[@id='image-container']").Attributes["data-preview-url"].Value;
                            Post_MediaFormat = PageNode.SelectSingleNode(".//section[@id='image-container']").Attributes["data-file-ext"].Value;
                            Post_Tags = PageNode.SelectSingleNode(".//section[@id='image-container']").Attributes["data-tags"].Value;
                            Download_Size = uint.Parse(PageNode.SelectSingleNode(".//section[@id='image-container']").Attributes["data-size"].Value);

                            Module_Downloader.AddDownloadItem2Queue(
                                PageURL: WebAddress,
                                MediaURL: Post_MediaURL,
                                ThumbnailURL: Post_ThumbURL,
                                MediaFormat: Post_MediaFormat,
                                e6PostID: Post_ID,
                                e6Tags: Post_Tags,
                                e6Download: true,
                                DL_Size: Download_Size);
                        }
                        else //multi
                        {
                            SpecialSaveFolder = Module_Downloader.SelectFolderPopup(SpecialSaveFolder);
                            if (WebAddress.Contains("tags=")) //leave the tags check, don't want download without the tags.
                            {
                                //If page has more than 1 page then ask to grab all
                                if (PageCount > 1 && CurrentPage == 1)
                                {
                                    MessageBoxResult MessageBoxResultTemp = Window_Main._RefHolder.Dispatcher.Invoke(() => { return MessageBox.Show(Window_Main._RefHolder, "Do you want to download all images with current tags?\nPress no if you want current page only.", "Download", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Yes); });
                                    if (MessageBoxResultTemp == MessageBoxResult.Cancel) return;
                                    if (MessageBoxResultTemp == MessageBoxResult.Yes)
                                    {
                                        string TagQuery = WebAddress;
                                        TagQuery = TagQuery.Substring(TagQuery.IndexOf("tags=") + 5);

                                        Grab_MediaWithTags(TagQuery, SpecialSaveFolder);
                                        return;
                                    }
                                }
                            }

                            //If single page then just grab this (single) page
                            HtmlNodeCollection NodeSelector = PageNode.SelectNodes(".//div[@id='posts']/section[@class='posts-container']/article");
                            if (NodeSelector != null)
                            {
                                //lock should already be in background thread as the task is done in background
                                lock (Module_Downloader._2Download_DownloadItems)
                                {
                                    foreach (HtmlNode Post in NodeSelector)
                                    {
                                        if (!Post.Attributes["class"].Value.Contains("blacklisted"))
                                        {
                                            Post_MediaURL = Post.Attributes["data-file-url"].Value;
                                            if (Module_Downloader.CheckDownloadQueue4Duplicate(Post_MediaURL)) continue;

                                            Download_Size = uint.Parse(Post.Attributes["data-size"].Value);
                                            Module_Downloader.AddDownloadItem2Queue(
                                                PageURL: WebAddress,
                                                MediaURL: Post_MediaURL,
                                                ThumbnailURL: Post.Attributes["data-preview-url"].Value,
                                                MediaFormat: Post.Attributes["data-file-ext"].Value,
                                                e6PostID: Post.Attributes["data-id"].Value,
                                                e6Tags: Post.Attributes["data-tags"].Value,
                                                e6Download: true,
                                                DL_Folder: SpecialSaveFolder,
                                                DL_Size: Download_Size,
                                                LockDLList: false);
                                        }
                                    }
                                }
                            }
                        }
                        break;
                    }

                case "pools":
                    {
                        //If page has more than 1 page ask to grab all
                        if (PageCount > 1 && CurrentPage == 1)
                        {
                            MessageBoxResult MessageBoxResultTemp = Window_Main._RefHolder.Dispatcher.Invoke(() => { return MessageBox.Show(Window_Main._RefHolder, "Do you want to download the whole pool?\nPress no if you want current page only.", "Download", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Yes); });
                            if (MessageBoxResultTemp == MessageBoxResult.Cancel) return;
                            if (MessageBoxResultTemp == MessageBoxResult.Yes)
                            {
                                string PoolID = HtmlDocumentTemp.DocumentNode.SelectSingleNode(".//li[@id='subnav-show']/a").Attributes["href"].Value;
                                PoolID = PoolID.Substring(PoolID.LastIndexOf('/') + 1);

                                Grab_Pool(PoolID);
                                return;
                            }
                        }

                        //If single page then just grab this (single) page
                        HtmlNodeCollection NodeSelector = PageNode.SelectNodes(".//div[@id='posts']/section[@class='posts-container']/article");
                        if (NodeSelector != null)
                        {
                            List<string> PoolPages = new List<string>();
                            if (CurrentPage > 1)
                            {
                                string PoolID = PageNode.SelectSingleNode(".//div[@id='a-show']//a").Attributes["href"].Value.Replace("/posts?tags=pool%3A", null);

                                string? JSON_PoolData = await Module_e621Data.DataDownload($"https://e621.net/pools/{PoolID}.json");
                                if (string.IsNullOrEmpty(JSON_PoolData) || JSON_PoolData.StartsWith('ⓔ') || JSON_PoolData.Length < 32) return;

                                PoolPages = JObject.Parse(JSON_PoolData)["post_ids"].Values<string>().ToList();
                            }

                            char[] invalidChars = Path.GetInvalidFileNameChars();
                            string PoolName = PageNode.SelectSingleNode(".//div[@id='a-show']//a").InnerText;
                            PoolName = string.Concat(PoolName.Where(c => !invalidChars.Contains(c)));

                            int PoolIndex = 0;

                            //lock should already be in background thread as the task is done in background
                            lock (Module_Downloader._2Download_DownloadItems)
                            {
                                foreach (HtmlNode Post in NodeSelector)
                                {
                                    if (Post.Attributes["data-flags"].Value.Equals("deleted")) continue;

                                    Post_MediaURL = Post.Attributes["data-file-url"].Value;
                                    if (Module_Downloader.CheckDownloadQueue4Duplicate(Post_MediaURL, PoolName)) continue;

                                    Post_ID = Post.Attributes["data-id"].Value;
                                    string PoolPostIndex = CurrentPage > 1 ? PoolPages.IndexOf(Post_ID).ToString() : PoolIndex.ToString();
                                    Download_Size = uint.Parse(Post.Attributes["data-size"].Value);

                                    Module_Downloader.AddDownloadItem2Queue(
                                               PageURL: WebAddress,
                                               MediaURL: Post_MediaURL,
                                               ThumbnailURL: Post.Attributes["data-preview-url"].Value,
                                               MediaFormat: Post.Attributes["data-file-ext"].Value,
                                               e6PostID: Post.Attributes["data-id"].Value,
                                               e6PoolName: PoolName,
                                               e6PoolPostIndex: PoolPostIndex,
                                               e6Tags: Post.Attributes["data-tags"].Value,
                                               e6Download: true,
                                               DL_Size: Download_Size,
                                               LockDLList: false);

                                    PoolIndex += 1;
                                }
                            }
                        }
                        break;
                    }

                case "popular":
                    {
                        HtmlNodeCollection NodeSelector = PageNode.SelectNodes(".//div[@id='posts']/section[@class='posts-container']/article");
                        if (NodeSelector != null)
                        {
                            SpecialSaveFolder = Module_Downloader.SelectFolderPopup(SpecialSaveFolder);

                            //lock should already be in background thread as the task is done in background
                            lock (Module_Downloader._2Download_DownloadItems)
                            {
                                foreach (HtmlNode Post in NodeSelector)
                                {
                                    if (!Post.Attributes["class"].Value.Contains("blacklisted"))
                                    {
                                        Post_MediaURL = Post.Attributes["data-file-url"].Value;
                                        if (Module_Downloader.CheckDownloadQueue4Duplicate(Post_MediaURL)) continue;

                                        Download_Size = uint.Parse(Post.Attributes["data-size"].Value);
                                        Module_Downloader.AddDownloadItem2Queue(
                                              PageURL: WebAddress,
                                              MediaURL: Post_MediaURL,
                                              ThumbnailURL: Post.Attributes["data-preview-url"].Value,
                                              MediaFormat: Post.Attributes["data-file-ext"].Value,
                                              e6PostID: Post.Attributes["data-id"].Value,
                                              e6Tags: Post.Attributes["data-tags"].Value,
                                              e6Download: true,
                                              DL_Folder: SpecialSaveFolder,
                                              DL_Size: Download_Size,
                                              LockDLList: false);
                                    }
                                }
                            }
                        }
                        break;
                    }

                case "favorites":
                    {
                        SpecialSaveFolder = Module_Downloader.SelectFolderPopup(SpecialSaveFolder);

                        //If page has more than 1 page then ask to grab all
                        if (PageCount > 1 && CurrentPage == 1)
                        {
                            MessageBoxResult MessageBoxResultTemp = Window_Main._RefHolder.Dispatcher.Invoke(() => { return MessageBox.Show(Window_Main._RefHolder, "Do you want to download all favorites?\nPress no if you want current page only.", "Download", MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Yes); });
                            if (MessageBoxResultTemp == MessageBoxResult.Cancel) return;
                            if (MessageBoxResultTemp == MessageBoxResult.Yes)
                            {
                                string TagQuery = PageNode.SelectSingleNode(".//textarea[@id='tags']").InnerText;
                                Grab_MediaWithTags(TagQuery, SpecialSaveFolder);
                                return;
                            }
                        }

                        //If single page then just grab this (single) page
                        HtmlNodeCollection NodeSelector = PageNode.SelectNodes(".//div[@id='posts']/section[@class='posts-container']/article");
                        if (NodeSelector != null)
                        {
                            //lock should already be in background thread as the task is done in background
                            lock (Module_Downloader._2Download_DownloadItems)
                            {
                                foreach (HtmlNode Post in NodeSelector)
                                {
                                    if (!Post.Attributes["class"].Value.Contains("blacklisted"))
                                    {
                                        Post_MediaURL = Post.Attributes["data-file-url"].Value;
                                        if (Module_Downloader.CheckDownloadQueue4Duplicate(Post_MediaURL)) continue;

                                        Download_Size = uint.Parse(Post.Attributes["data-size"].Value);
                                        Module_Downloader.AddDownloadItem2Queue(
                                           PageURL: WebAddress,
                                           MediaURL: Post_MediaURL,
                                           ThumbnailURL: Post.Attributes["data-preview-url"].Value,
                                           MediaFormat: Post.Attributes["data-file-ext"].Value,
                                           e6PostID: Post.Attributes["data-id"].Value,
                                           e6Tags: Post.Attributes["data-tags"].Value,
                                           e6Download: true,
                                           DL_Folder: SpecialSaveFolder,
                                           DL_Size: Download_Size,
                                           LockDLList: false);
                                    }
                                }
                            }
                        }
                        break;
                    }
            }
        }

        private static HashSet<string> CreateTagList(string PostTags, string RatingTag)
        {
            HashSet<string> TempList = PostTags.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            TempList.Add("rating:" + RatingTag);
            return TempList;
        }

        internal static void MD5_2_URL(JToken cPost, out string MediaURL, out string ThumbnailURL)
        {
            string MD5 = (string)cPost["md5"];
            MediaURL = $"https://static1.e621.net/data/{MD5.Substring(0, 2)}/{MD5.Substring(2, 2)}/{MD5}.{(string)cPost["file_ext"]}";
            ThumbnailURL = $"https://static1.e621.net/data/preview/{MD5.Substring(0, 2)}/{MD5.Substring(2, 2)}/{MD5}.jpg";
        }

        private static void Update_APIStatus(string StatusMessage, bool ButtonEnable)
        {
            Window_Main._RefHolder.Dispatcher.BeginInvoke(() =>
            {
                Window_Main._RefHolder.DownloadQueue_StatusTextBlock.Text = $"API DL Status: {StatusMessage}";
                Window_Main._RefHolder.DownloadQueue_CancelAPIDL.IsEnabled = ButtonEnable;
            });
        }

        internal async static Task Grab_MediaWithTags(string TagQuery, string? FolderName)
        {
            Window_Main._RefHolder.Dispatcher.BeginInvoke(() => { Window_Main._RefHolder.DownloadQueue_CancelAPIDL.IsEnabled = true; });

            string PostRequestString = $"https://e621.net/posts.json?limit=320&tags={TagQuery}&mode=thumbnails";
            int PageCounter = 1;

        GrabAnotherAPIPage:
            Update_APIStatus($"Working on Tags - Page {PageCounter}", true);

            string? e6JSONResult = await Module_e621APIController.EnqueuePriorityWork(() => Module_e621Data.DataDownload($"{PostRequestString}{(PageCounter > 1 ? $"&page={PageCounter}" : null)}"));
            if (string.IsNullOrEmpty(e6JSONResult) || e6JSONResult.StartsWith('ⓔ'))
            {
                Module_Downloader.Report_Info($"Posts API response error for query: {{{TagQuery}}}");
                Update_APIStatus("Suspended.", false);
                return;
            }
            else
            {
                if (e6JSONResult.Equals("[]")) //blank response, no posts for query
                {
                    if (PageCounter == 1) Module_Downloader.Report_Info($"No results for query: {{{TagQuery}}}");
                    Update_APIStatus("Suspended.", false);
                    return;
                }

                if (e6JSONResult.Length < 32)
                {
                    Module_Downloader.Report_Info($"Posts API unexpected response error for query: {{{TagQuery}}}");
                    Update_APIStatus("Suspended.", false);
                    return;
                }
            }

            JArray Posts_Array = JArray.Parse(e6JSONResult);

            //lock should already be in background thread as the task is done in background
            lock (Module_Downloader._2Download_DownloadItems)
            {
                foreach (JToken cPost in Posts_Array)
                {
                    HashSet<string> TempTagList = CreateTagList((string)cPost["tags"], (string)cPost["rating"]);
                    if (!Blacklist_Check(TempTagList))
                    {
                        string MediaURLTemp;
                        string ThumbnailURLTemp;
                        MD5_2_URL(cPost, out MediaURLTemp, out ThumbnailURLTemp);

                        if (Module_Downloader.CheckDownloadQueue4Duplicate(MediaURLTemp)) continue;

                        string PostID = (string)cPost["id"];
                        uint Download_Size = (uint)cPost["size"];

                        Module_Downloader.AddDownloadItem2Queue(
                            PageURL: $"https://e621.net/posts/{PostID}",
                            MediaURL: MediaURLTemp,
                            ThumbnailURL: ThumbnailURLTemp,
                            MediaFormat: (string)cPost["file_ext"],
                            e6PostID: PostID,
                            e6Tags: string.Join(' ', TempTagList),
                            e6Download: true,
                            DL_Folder: FolderName,
                            DL_Size: Download_Size,
                            LockDLList: false);
                    }
                }
            }
            PageCounter += 1;
            Module_Downloader.UpdateDownloadTreeView();
            Module_Downloader.ModifyListCapacity();

            if (CancellationPending)
            {
                CancellationPending = false;
                Update_APIStatus("Suspended.", false);
                return;
            }
            if (Posts_Array.Children().Count() == 320)
            {
                goto GrabAnotherAPIPage;
            }

            Update_APIStatus("Suspended.", false);
        }

        internal async static Task Grab_Pool(string PoolID)
        {
            string? JSON_PoolData = await Module_e621APIController.EnqueuePriorityWork(() => Module_e621Data.DataDownload($"https://e621.net/pools/{PoolID}.json"));
            if (string.IsNullOrEmpty(JSON_PoolData) || JSON_PoolData.StartsWith('ⓔ') || JSON_PoolData.Length < 32)
            {
                Module_Downloader.Report_Info($"Pools API response error for pool#{PoolID}");
                Update_APIStatus("Suspended.", false);
                return;
            }

            JToken PoolJSON = JObject.Parse(JSON_PoolData);

            //Get Artist for folder name
            char[] invalidChars = Path.GetInvalidFileNameChars();
            string PoolName = ((string)PoolJSON["name"]).Replace('_', ' ').Trim();
            PoolName = string.Concat(PoolName.Where(c => !invalidChars.Contains(c)));
            string FolderPath = Path.Combine(AppSettings.Download_FolderLocation, @"e621\", PoolName);

            List<string> FoundComicPosts = new List<string>();
            if (Directory.Exists(FolderPath))
            {
                foreach (string FileFound in Directory.GetFiles(FolderPath))
                {
                    string CutPageName = FileFound.Substring(FileFound.LastIndexOf('_') + 1);
                    FoundComicPosts.Add(CutPageName);
                }
            }

            Window_Main._RefHolder.Dispatcher.BeginInvoke(() => { Window_Main._RefHolder.DownloadQueue_CancelAPIDL.IsEnabled = true; });

            List<string> PoolPages = PoolJSON["post_ids"].Values<string>().ToList();
            int SkippedPostsCounter = 0;
            string PoolRequestString = $"https://e621.net/posts.json?limit=320&tags=pool:{PoolID}&mode=thumbnails";
            int PageCounter = 1;

        GrabAnotherAPIPage:
            Update_APIStatus($"Working on Pool#{PoolID} - Page {PageCounter}", true);

            string? e6JSONResult = await Module_e621APIController.EnqueuePriorityWork(() => Module_e621Data.DataDownload($"{PoolRequestString}{(PageCounter > 1 ? $"&page={PageCounter}" : null)}"));
            if (string.IsNullOrEmpty(e6JSONResult) || e6JSONResult.StartsWith('ⓔ'))
            {
                Module_Downloader.Report_Info($"Pool Posts API response error for tags=pool:{PoolID}");
                Update_APIStatus("Suspended.", false);
                goto ExitFromStuff;
            }
            else
            {
                if (e6JSONResult.Equals("[]")) //blank response, no posts for query
                {
                    Module_Downloader.Report_Info($"No results for tags=pool:{PoolID}");
                    Update_APIStatus("Suspended.", false);
                    goto ExitFromStuff;
                }

                if (e6JSONResult.Length < 32)
                {
                    Module_Downloader.Report_Info($"Posts API unexpected response error for tags=pool:{PoolID}");
                    Update_APIStatus("Suspended.", false);
                    goto ExitFromStuff;
                }
            }

            JArray Posts_Array = JArray.Parse(e6JSONResult);

            //lock should already be in background thread as the task is done in background
            lock (Module_Downloader._2Download_DownloadItems)
            {
                foreach (JToken cPost in Posts_Array)
                {
                    string MediaURLTemp;
                    string ThumbnailURLTemp;
                    MD5_2_URL(cPost, out MediaURLTemp, out ThumbnailURLTemp);

                    string PicName = MediaURLTemp.Substring(MediaURLTemp.LastIndexOf('/') + 1);
                    if (FoundComicPosts.Contains(PicName))
                    {
                        SkippedPostsCounter += 1;
                        continue;
                    }

                    if (Module_Downloader.CheckDownloadQueue4Duplicate(MediaURLTemp)) continue;

                    HashSet<string> TempTagList = CreateTagList((string)cPost["tags"], (string)cPost["rating"]);
                    string? PostID = (string?)cPost["id"];
                    uint Download_Size = (uint)cPost["size"];

                    Module_Downloader.AddDownloadItem2Queue(
                        PageURL: $"https://e621.net/posts/{PostID}",
                        MediaURL: MediaURLTemp,
                        ThumbnailURL: ThumbnailURLTemp,
                        MediaFormat: (string)cPost["file_ext"],
                        e6PostID: PostID,
                        e6PoolName: PoolName,
                        e6PoolPostIndex: PoolPages.IndexOf(PostID).ToString(),
                        e6Tags: string.Join(' ', TempTagList),
                        e6Download: true,
                        DL_Size: Download_Size,
                        LockDLList: false);
                }
            }
            PageCounter++;
            Module_Downloader.UpdateDownloadTreeView();
            Module_Downloader.ModifyListCapacity();

            if (CancellationPending)
            {
                CancellationPending = false;
                goto ExitFromStuff;
            }
            if (Posts_Array.Children().Count() == 320)
            {
                goto GrabAnotherAPIPage;
            }

        ExitFromStuff:
            if (SkippedPostsCounter > 0)
            {
                Module_Downloader.Report_Info($"{PoolName}: {SkippedPostsCounter} page{(SkippedPostsCounter > 1 ? "s" : null)} skipped as they already exist");
            }
            Update_APIStatus("Suspended.", false);
        }

        private static bool Blacklist_Check(HashSet<string> PostTags)
        {
            if (AppSettings.Blacklist.Any())
            {
                foreach (string BlacklistLine in AppSettings.Blacklist)
                {
                    if (BlacklistLine.Contains('-'))
                    {
                        HashSet<string> BlacklistLineList = BlacklistLine.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
                        int HitCounter = 0;
                        foreach (string BlacklistTag in BlacklistLineList)
                        {
                            string BlacklistTagTemp = BlacklistTag;
                            if (BlacklistTag.StartsWith('-'))
                            {
                                BlacklistTagTemp = BlacklistTag.Substring(1);
                                if (!PostTags.Contains(BlacklistTagTemp)) HitCounter++;
                                continue;
                            }

                            if (PostTags.Contains(BlacklistTagTemp)) HitCounter++;
                        }

                        if (HitCounter == BlacklistLineList.Count) return true;
                        continue;
                    }

                    if (BlacklistLine.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(tag => PostTags.Contains(tag)))
                    {
                        return true;
                    }
                }
                return false;
            }
            return false;
        }
    }
}