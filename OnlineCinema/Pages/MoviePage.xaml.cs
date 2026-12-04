using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using OnlineCinema.Helpers;

namespace OnlineCinema.Pages
{
    /// <summary>
    /// Логика взаимодействия для MoviePage.xaml
    /// </summary>
    /// 

    public class ReviewItem
    {
        public string Author { get; set; }
        public string Info { get; set; }
        public string Text { get; set; }
    }
    public partial class MoviePage : Page
    {
        private readonly int _movieId;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        private bool _isPlaying;
        private bool _syncSlider;

        public MoviePage(int movieId)
        {
            InitializeComponent();

            _movieId = movieId;

            _timer.Tick += Timer_Tick;
            Loaded += MoviePage_Loaded;
            Unloaded += MoviePage_Unloaded;

            RatingCombo.ItemsSource = Enumerable.Range(1, 10).ToList();
            Player.Volume = VolumeSlider.Value;
        }

        private void MoviePage_Loaded(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.IsLoggedIn)
            {
                NavigationService?.Navigate(new AuthPage());
                return;
            }

            try
            {
                LoadMovie();
                LoadRatings();
                LoadReviews();
            }
            catch (Exception ex)
            {
                string details = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                MessageBox.Show("Не удалось загрузить фильм: \n" + details, "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MoviePage_Unloaded(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            Player.Stop();
            Player.Close();
        }

        private void LoadMovie()
        {
            using (var db = new OnlineCinemaDBEntities())
            {
                var movie = db.movies.Include(m => m.genres).FirstOrDefault(m => m.id == _movieId);
                if (movie == null)
                {
                    MessageBox.Show("Фильм не найден.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                    NavigationService?.Navigate(new HomePage());
                    return;
                }

                TitleText.Text = movie.title;

                // Строка "1999 • 136 мин • 16+ • Фантастика, Боевик"
                var parts = new List<string>();
                if (movie.releae_year != null) parts.Add(movie.releae_year.ToString());

                if (movie.duration_minutes != null) parts.Add(movie.duration_minutes + " мин");

                if (!string.IsNullOrEmpty(movie.age_rating)) parts.Add(movie.age_rating);

                parts.Add(string.Join(", ", movie.genres.Select(g => g.name)));

                InfoText.Text = string.Join(" • ", parts.Where(p => p.Length > 0));

                DescText.Text = string.IsNullOrWhiteSpace(movie.decription) ? "Описание отсутствует." : movie.decription;


                var roleNames = db.person_roles.ToDictionary(r => r.id, r => r.name);
                var crew = db.movie_persons.Include(mp => mp.persons).Where(mp => mp.movie_id == _movieId).ToList();

                DirectorText.Text = "Режиссёр: " + JoinOrDash(
                    crew.Where(c => RoleOf(roleNames, c.role_id) == "Режиссёр").Select(c => c.persons.full_name));
                ActorsText.Text = "В ролях: " + JoinOrDash(
                    crew.Where(c => RoleOf(roleNames, c.role_id) == "Актёр").Select(c => c.persons.full_name));

                SetupPlayer(movie.video_url);
            }
        }

        private static string RoleOf(Dictionary<int, string> roles, int role_id) =>
            roles.TryGetValue(role_id, out string name) ? name : "";

        private static string JoinOrDash(IEnumerable<string> names)
        {
            string result = string.Join(", ", names);
            return result.Length == 0 ? "-" : result;
        }

        private void SetupPlayer(string VideoPath)
        {
            string full = Path.IsPathRooted(VideoPath ?? "") ? VideoPath :
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, VideoPath ?? "");

            if (string.IsNullOrWhiteSpace(VideoPath) || !File.Exists(full))
            {
                PlayerHint.Text = "Видеофайл не найден:\n" + full;
                PlayerHint.Visibility = Visibility.Visible;
                ButtonPlayPause.IsEnabled = false;
                return;
            }

            PlayerHint.Visibility = Visibility.Collapsed;
            ButtonPlayPause.IsEnabled = true;
            SetPlaying(false);

            Player.Source = new Uri(full, UriKind.Absolute);

            Player.Play();
            Player.Pause();
        }

        private void Player_MediaOpened(object sender, RoutedEventArgs e)
        {
            if (Player.NaturalDuration.HasTimeSpan)
            {
                _syncSlider = true;
                Progress.Maximum = Player.NaturalDuration.TimeSpan.TotalSeconds;
                _syncSlider = false;
            }
            UpdateTime();
            _timer.Start();
        }

        private void Player_MediaEnded(object sender, RoutedEventArgs e)
        {
            Player.Stop();
            SetPlaying(false);
            MoveSlider(0);
            UpdateTime();
        }

        private void Player_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            PlayerHint.Text = "Не удалось воспроизвести видео:\n" + e.ErrorException.Message +
                              "\n\nПроверьте формат файла (подходит mp4 с кодеком H.264).";
            PlayerHint.Visibility = Visibility.Visible;
            SetPlaying(false);
        }

        private void ButtonPlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (_isPlaying) { Player.Pause(); SetPlaying(false); }
            else { Player.Play(); SetPlaying(true); }
        }

        private void ButtonStop_Click(object sender, RoutedEventArgs e)
        {
            Player.Stop();
            SetPlaying(false);
            MoveSlider(0);
            UpdateTime();
        }

        private void SetPlaying(bool playing)
        {
            _isPlaying = playing;
            ButtonPlayPause.Content = playing ? "Пауза" : "▶  Смотреть";
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            if (!Progress.IsMouseCaptureWithin)       // пока тянут ползунок мышью, таймер его не трогает
                MoveSlider(Player.Position.TotalSeconds);
            // будет сохранение для истории просмотров
        }

        private void MoveSlider(double seconds)
        {
            _syncSlider = true;
            Progress.Value = Math.Min(seconds, Progress.Maximum);
            _syncSlider = false;
        }

        private void Progress_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_syncSlider) return;
            Player.Position = TimeSpan.FromSeconds(e.NewValue);
            UpdateTime();
        }

        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (Player != null) Player.Volume = e.NewValue;
        }

        private void UpdateTime()
        {
            TimeSpan total = Player.NaturalDuration.HasTimeSpan ? Player.NaturalDuration.TimeSpan : TimeSpan.Zero;
            TimeText.Text = FormatTime(Player.Position) + " / " + FormatTime(total);
        }

        private static string FormatTime(TimeSpan t)
            => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");

        private void LoadRatings()
        {
            using(var db = new OnlineCinemaDBEntities())
            {
                var query = db.ratings.Where(r => r.movie_id == _movieId);
                int count = query.Count();

                double? avg = query.Select(r => (double?)r.rating_value).Average();

                AvgText.Text = count == 0
                    ? "Оценок пока нет"
                    : $"Средняя оценка: {avg.Value:0.0} из 10 (оценок: {count})";

                var mine = query.FirstOrDefault(r => r.user_id == CurrentUser.Id);
                RatingCombo.SelectedItem = mine?.rating_value;
                ButtonRate.Content = mine == null ? "Оценить" : "Изменить оценку";
            }
        }

        private void ButtonRate_Click(object sender, RoutedEventArgs e)
        {
            if (!(RatingCombo.SelectedItem is int value))
            {
                MessageBox.Show("Выберите оценку от 1 до 10.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var db = new OnlineCinemaDBEntities())
                {
                    // "Обновить или добавить": в таблице уникальная пара (пользователь, фильм)
                    var rating = db.ratings.FirstOrDefault(r => r.movie_id == _movieId && r.user_id == CurrentUser.Id);
                    if (rating == null)
                    {
                        db.ratings.Add(new ratings
                        {
                            user_id = CurrentUser.Id,
                            movie_id = _movieId,
                            rating_value = value,
                            created_at = DateTime.Now
                        });
                    }
                    else
                    {
                        rating.rating_value = value;
                    }
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                string details = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                MessageBox.Show("Не удалось сохранить оценку:\n" + details, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            LoadRatings();
            LoadReviews();
        }

        private void LoadReviews()
        {
            using (var db = new OnlineCinemaDBEntities())
            {
                var rated = db.ratings.Where(r => r.movie_id == _movieId)
                                      .ToDictionary(r => r.user_id, r => r.rating_value);

                var items = db.reviews
                              .Include(r => r.Users)                 // в вашей модели класс называется Users
                              .Where(r => r.movie_id == _movieId)
                              .OrderByDescending(r => r.created_at)
                              .ToList()
                              .Select(r => new ReviewItem
                              {
                                  Author = r.Users.full_name,
                                  Info = r.created_at.ToString("dd.MM.yyyy HH:mm") +
                                         (rated.ContainsKey(r.user_id) ? "  •  оценка " + rated[r.user_id] + "/10" : ""),
                                  Text = r.review_text
                              })
                              .ToList();

                ReviewsList.ItemsSource = items;
                NoReviewsText.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void ButtonReview_Click(object sender, RoutedEventArgs e)
        {
            string text = ReviewBox.Text.Trim();
            if (text.Length == 0)
            {
                MessageBox.Show("Напишите текст отзыва.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                using (var db = new OnlineCinemaDBEntities())
                {
                    db.reviews.Add(new reviews
                    {
                        user_id = CurrentUser.Id,
                        movie_id = _movieId,
                        review_text = text,
                        created_at = DateTime.Now,
                        is_moderated = true       // модерации пока нет: показываем сразу
                    });
                    db.SaveChanges();
                }
            }
            catch (Exception ex)
            {
                string details = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                MessageBox.Show("Не удалось отправить отзыв:\n" + details, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            ReviewBox.Clear();
            LoadReviews();
        }
    }
}
