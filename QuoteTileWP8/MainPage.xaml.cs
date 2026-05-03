using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;
using Windows.Web.Http;
using Newtonsoft.Json;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Notifications;
using Windows.Data.Xml.Dom;

// The Blank Page item template is documented at http://go.microsoft.com/fwlink/?LinkId=391641

namespace QuoteTileWP8
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class MainPage : Page
    {
        private List<Quote> Favorites = new List<Quote>();
        private const string FavoritesFileName = "favorites.json";

        public MainPage()
        {
            this.InitializeComponent();

            this.NavigationCacheMode = NavigationCacheMode.Required;
        }

        /// <summary>
        /// Invoked when this page is about to be displayed in a Frame.
        /// </summary>
        /// <param name="e">Event data that describes how this page was reached.
        /// This parameter is typically used to configure the page.</param>
        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            await LoadFavoritesFromFile();

            if (QuoteText.Text == "Loading..." || string.IsNullOrEmpty(QuoteText.Text))
            {
                await LoadQuote();
            }
        }

        private void AnimateQuote()
        {
            QuoteText.Opacity = 0;
            AuthorText.Opacity = 0;

            var sb = new Storyboard();

            var quoteAnim = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(600) // 👈 longer
            };

            Storyboard.SetTarget(quoteAnim, QuoteText);
            Storyboard.SetTargetProperty(quoteAnim, "Opacity");

            var authorAnim = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = TimeSpan.FromMilliseconds(600), // 👈 longer
                BeginTime = TimeSpan.FromMilliseconds(120) // slight stagger still
            };

            Storyboard.SetTarget(authorAnim, AuthorText);
            Storyboard.SetTargetProperty(authorAnim, "Opacity");

            sb.Children.Add(quoteAnim);
            sb.Children.Add(authorAnim);

            sb.Begin();
        }

        private void UpdateLiveTile(string quote, string author)
        {
            var tileXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileWide310x150Text09);
            var textNodes = tileXml.GetElementsByTagName("text");

            if (textNodes.Length > 0)
                textNodes[0].InnerText = quote;   // header (can still be long)

            if (textNodes.Length > 1)
                textNodes[1].InnerText = author;  // body (wrapped)

            // fallback square tile
            var squareXml = TileUpdateManager.GetTemplateContent(TileTemplateType.TileSquare150x150Text04);
            var squareTextNodes = squareXml.GetElementsByTagName("text");

            if (squareTextNodes.Length > 0)
                squareTextNodes[0].InnerText = quote;

            if (squareTextNodes.Length > 1)
                squareTextNodes[1].InnerText = author;

            var bindingNode = squareXml.GetElementsByTagName("binding").Item(0);

            if (bindingNode != null)
            {
                var binding = tileXml.ImportNode(bindingNode, true);
                tileXml.GetElementsByTagName("visual").Item(0).AppendChild(binding);
            }

            var tileNotification = new TileNotification(tileXml);
            TileUpdateManager.CreateTileUpdaterForApplication().Update(tileNotification);
        }

        private async Task LoadQuote()
        {
            try
            {
                var client = new Windows.Web.Http.HttpClient();

                var url = $"http://api.quotable.io/random?cb={Guid.NewGuid()}";

                var response = await client.GetStringAsync(new Uri(url));

                var quote = JsonConvert.DeserializeObject<Quote>(response);

                // ✅ set text FIRST
                QuoteText.Text = "\"" + quote.content + "\"";
                AuthorText.Text = "- " + quote.author;

                // ✅ then animate
                AnimateQuote();

                UpdateLiveTile(quote.content, "- " + quote.author);
            }
            catch (Exception ex)
            {
                QuoteText.Text = "ERROR: " + ex.Message;
                AuthorText.Text = "";
            }
        }

        private void FavoritesList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var quote = e.ClickedItem as Quote;
            if (quote == null) return;

            // set content first
            QuoteText.Text = quote.content;
            AuthorText.Text = "- " + quote.author;

            // switch pivot immediately
            MainPivot.SelectedIndex = 0;

            // animate AFTER UI update (important)
            AnimateQuote();

            UpdateLiveTile(quote.content, "- " + quote.author);
        }

        private async void DeleteFavorite_Click(object sender, RoutedEventArgs e)
        {
            var quote = (sender as Button)?.Tag as Quote;
            if (quote == null) return;

            Favorites.Remove(quote);
            LoadFavoritesUI();
            await SaveFavoritesToFile();
        }

        private async void RefreshQuote_Click(object sender, RoutedEventArgs e)
        {
            QuoteText.Text = "Loading...";
            AuthorText.Text = "";

            QuoteText.Opacity = 0.2;

            await Task.Delay(50);

            await LoadQuote();
        }

        private async void SaveFavorite_Click(object sender, RoutedEventArgs e)
        {
            var quote = new Quote
            {
                content = QuoteText.Text,
                author = AuthorText.Text.Replace("-", "").Trim()
            };

            Favorites.Add(quote);

            LoadFavoritesUI();
            await SaveFavoritesToFile();
        }

        private async Task LoadFavoritesFromFile()
        {
            try
            {
                var folder = ApplicationData.Current.LocalFolder;

                var file = await folder.GetFileAsync(FavoritesFileName);
                var json = await FileIO.ReadTextAsync(file);

                Favorites = JsonConvert.DeserializeObject<List<Quote>>(json)
                            ?? new List<Quote>();

                LoadFavoritesUI();
            }
            catch
            {
                Favorites = new List<Quote>();
            }
        }

        private void LoadFavoritesUI()
        {
            FavoritesList.ItemsSource = null;
            FavoritesList.ItemsSource = Favorites;
        }

        private async Task SaveFavoritesToFile()
        {
            var folder = ApplicationData.Current.LocalFolder;
            var file = await folder.CreateFileAsync(
                FavoritesFileName,
                CreationCollisionOption.ReplaceExisting);

            var json = JsonConvert.SerializeObject(Favorites);

            await FileIO.WriteTextAsync(file, json);
        }
    }

    public class Quote
    {
        public string content { get; set; }
        public string author { get; set; }
    }
}
