using OnlineCinema.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Data.Entity;


namespace OnlineCinema.Pages
{
    /// <summary>Строка таблицы пользователей (простой класс только для показа).</summary>
    public class UserRow
    {
        public int Id { get; set; }
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Role { get; set; }
        public DateTime BirthDate { get; set; }
        public DateTime RegDate { get; set; }
    }

    /// <summary>
    /// Логика взаимодействия для UsersPage.xaml
    /// </summary>
    public partial class UsersPage : Page
    {
        private bool _loaded;      // фильтры не работают, пока страница не заполнила списки
        private const string AllRoles = "Все роли";

        public UsersPage()
        {
            InitializeComponent();
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            // Видеть список пользователей может только администратор
            if (!CurrentUser.IsAdmin)
            {
                MessageBox.Show("Доступ только для администратора.", "Нет доступа",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                NavigationService?.Navigate(new HomePage());
                return;
            }

            using (var db = new OnlineCinemaDBEntities())
            {
                var roleNames = new List<string> { AllRoles };
                roleNames.AddRange(db.roles.OrderBy(r => r.id).Select(r => r.name).ToList());
                RoleCombo.ItemsSource = roleNames;
                RoleCombo.SelectedIndex = 0;
            }
            _loaded = true;
            UpdateUsers();
        }

        private void Filter_Changed(object sender, RoutedEventArgs e) => UpdateUsers();

        private void UpdateUsers()
        {
            if (!_loaded) return;

            string text = SearchBox.Text.Trim();
            string role = RoleCombo.SelectedItem as string;

            using (var db = new OnlineCinemaDBEntities())
            {
                IQueryable<Users> query = db.Users.Include(u => u.roles);

                // Условия добавляем только если пользователь что-то выбрал
                if (text.Length > 0)
                    query = query.Where(u => u.full_name.Contains(text) || u.email.Contains(text));
                if (role != null && role != AllRoles)
                    query = query.Where(u => u.roles.name == role);

                query = SortCombo.SelectedIndex == 0
                    ? query.OrderBy(u => u.full_name)
                    : query.OrderByDescending(u => u.full_name);

                var rows = query.ToList().Select(u => new UserRow
                {
                    Id = u.id,
                    FullName = u.full_name,
                    Email = u.email,
                    Role = u.roles.name,
                    BirthDate = u.birth_date,
                    RegDate = u.registration_date
                }).ToList();

                UsersGrid.ItemsSource = rows;
                CountText.Text = "Найдено: " + rows.Count;
            }
        }

        private void ButtonClear_Click(object sender, RoutedEventArgs e)
        {
            SearchBox.Clear();
            SortCombo.SelectedIndex = 0;
            RoleCombo.SelectedIndex = 0;
        }


    }
}
