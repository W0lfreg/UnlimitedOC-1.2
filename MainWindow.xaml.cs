using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ComponentModel;
using System.Windows.Media.Animation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;



namespace UnlimitedOC
{
    public enum AppTheme
    {
        Xbox360,
        PS4
    }

    public partial class MainWindow : Window, INotifyPropertyChanged

    {
        private const string XboxThemePath = "Themes/Xbox360Theme.xaml";
        private const string PS4ThemePath = "Themes/PS4Theme.xaml";

        private readonly string _configPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini");

        private Button[]? _menuButtons;
        private int _menuIndex = 0;

        private ControllerType _controllerType = ControllerType.Auto;
        private AppTheme _currentTheme = AppTheme.Xbox360;
        private bool _gamepadEnabled = true;

        private GameEntry? _editingGame = null;
        private GameLibraryService _gameLibrary = null!;
        private List<GameEntry> _allGames = new();
        private DispatcherTimer _notificationTimer;
        // Коллекции для привязки к интерфейсу (ItemsControl)
        public ObservableCollection<GameEntry> FavoriteGames { get; } = new();
        public ObservableCollection<GameEntry> RecentlyAddedGames { get; } = new();

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private bool _isSidebarCollapsed;
        public bool IsSidebarCollapsed
        {
            get => _isSidebarCollapsed;
            set
            {
                if (_isSidebarCollapsed == value) return;
                _isSidebarCollapsed = value;
                OnPropertyChanged(nameof(IsSidebarCollapsed));
            }
        }
        public MainWindow()
        {
            InitializeComponent();

            // === НАСТРОЙКА ТАЙМЕРА УВЕДОМЛЕНИЙ ===
            _notificationTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3) // сколько секунд показывать тост
            };
            _notificationTimer.Tick += (s, e) =>
            {
                _notificationTimer.Stop();
                NotificationBorder.Visibility = Visibility.Collapsed;
            };


            _menuButtons = new[]
            {
                HomeNavButton,
                GamesNavButton,
                AddGameNavButton,
                SettingsNavButton,
                ExitNavButton
            };

            ThemeComboBox.SelectedIndex = 0;
            ApplyTheme(AppTheme.Xbox360);

            GamepadEnabledCheckBox.IsChecked = true;
            _gamepadEnabled = true;

            LoadConfig();

            ControllerManager.Instance.SetEnabled(_gamepadEnabled);
            ControllerManager.Instance.SetControllerType(_controllerType);
            HookControllerEvents();
            UpdateControllerButtonsState();
            UpdateGamepadUiForController();

            // === ЗАГРУЗКА ИГР ===
            _gameLibrary = new GameLibraryService();
            _allGames = _gameLibrary.LoadGames();

            // заполняем ObservableCollection по данным
            UpdateGameCollections();

            // Делаем окно своим DataContext, чтобы работали привязки в XAML
            DataContext = this;

            RefreshGamesList();


            ShowPanel(HomePanel, "Главная");
        }
        private void UpdateGameCollections()
        {
            FavoriteGames.Clear();
            RecentlyAddedGames.Clear();

            foreach (var g in _gameLibrary.GetFavoriteGames(_allGames, 4))
                FavoriteGames.Add(g);

            foreach (var g in _gameLibrary.GetRecentlyAdded(_allGames, 3))
                RecentlyAddedGames.Add(g);
        }
        private const double SidebarExpandedWidth = 260;
        private const double SidebarCollapsedWidth = 72;

        private void AnimateSidebar(double toWidth)
        {
            double fromWidth = SidebarRoot.ActualWidth;
            if (fromWidth == 0)
                fromWidth = SidebarRoot.Width;

            var anim = new DoubleAnimation
            {
                From = fromWidth,
                To = toWidth,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            SidebarRoot.BeginAnimation(FrameworkElement.WidthProperty, anim);
        }

        private void CollapseSidebar()
        {
            if (IsSidebarCollapsed) return;

            IsSidebarCollapsed = true;
            AnimateSidebar(SidebarCollapsedWidth);
        }

        private void ExpandSidebar()
        {
            if (!IsSidebarCollapsed) return;

            IsSidebarCollapsed = false;
            AnimateSidebar(SidebarExpandedWidth);
        }
        private void GameTileButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is GameEntry game)
            {
                LaunchGame(game);
            }
        }
        private void RefreshGamesList()
        {
            if (GamesListBox != null)
            {
                GamesListBox.ItemsSource = null;
                GamesListBox.ItemsSource = _allGames
                    .OrderBy(g => g.Title)
                    .ToList();
            }
        }
        private void ClearAddGameForm()
        {
            AddGameTitleTextBox.Text = string.Empty;
            AddGamePathTextBox.Text = string.Empty;
            AddGameArgsTextBox.Text = string.Empty;
            AddGamePlatformTextBox.Text = string.Empty;
            AddGameFavoriteCheckBox.IsChecked = false;
        }
        private void AddGameClearButton_Click(object sender, RoutedEventArgs e)
        {
            ClearAddGameForm();
        }
        private void GamesListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (GamesListBox.SelectedItem is GameEntry game)
            {
                LaunchGame(game); // та же функция, что вызывается из GameTileButton_Click
            }
        }
        private void ShowNotification(string message)
        {
            NotificationText.Text = message;
            NotificationBorder.Visibility = Visibility.Visible;

            _notificationTimer.Stop();
            _notificationTimer.Start();
        }
        private void AddGameCoverBrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Выберите обложку игры",
                Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Все файлы|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                AddGameCoverTextBox.Text = dialog.FileName;
            }
        }
        #region запуск игры
        private void LaunchGame(GameEntry game)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(game.ExecutablePath) ||
                    !File.Exists(game.ExecutablePath))
                {
                    MessageBox.Show(
                        $"Файл запуска не найден:\n{game.ExecutablePath}",
                        "Запуск игры",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                var psi = new ProcessStartInfo
                {
                    FileName = game.ExecutablePath,
                    Arguments = game.Arguments,
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(game.ExecutablePath) ?? string.Empty
                };

                Process.Start(psi);

                // обновляем время последнего запуска
                game.LastPlayedAt = DateTime.Now;
                _gameLibrary.SaveGames(_allGames);
                UpdateGameCollections();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Не удалось запустить игру:\n{ex.Message}",
                    "Ошибка запуска",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        #endregion

        #region savebutton
        private void AddGameSaveButton_Click(object sender, RoutedEventArgs e)
        {
            var title = AddGameTitleTextBox.Text.Trim();
            var path = AddGamePathTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(title))
            {
                MessageBox.Show("Введите название игры.", "Сохранение игры",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                //MessageBox.Show("Выберите корректный файл запуска игры.", "Сохранение игры",
                //MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // РЕЖИМ РЕДАКТИРОВАНИЯ
            if (_editingGame != null)
            {
                _editingGame.Title = title;
                _editingGame.ExecutablePath = path;
                _editingGame.Arguments = AddGameArgsTextBox.Text.Trim();
                _editingGame.Platform = AddGamePlatformTextBox.Text.Trim();
                _editingGame.IsFavorite = AddGameFavoriteCheckBox.IsChecked == true;
                _editingGame.CoverPath = AddGameCoverTextBox.Text.Trim();

                _gameLibrary.SaveGames(_allGames);
                UpdateGameCollections();
                RefreshGamesList();

                //MessageBox.Show("Изменения сохранены.", "Редактирование игры",
                //MessageBoxButton.OK, MessageBoxImage.Information);
                ShowNotification("Изменения сохранены");

                _editingGame = null;
                AddGameSaveButton.Content = "Сохранить игру";

                // 🔸 ПЕРЕХОД ВО ВКЛАДКУ "ИГРЫ"
                _menuIndex = 1; // индекс кнопки "Игры" в массиве _menuButtons
                ShowPanel(GamesPanel, "Игры");
                return;
            }

            // РЕЖИМ ДОБАВЛЕНИЯ
            var game = new GameEntry
            {
                Title = title,
                ExecutablePath = path,
                Arguments = AddGameArgsTextBox.Text.Trim(),
                Platform = AddGamePlatformTextBox.Text.Trim(),
                CoverPath = AddGameCoverTextBox.Text.Trim(),
                IsFavorite = AddGameFavoriteCheckBox.IsChecked == true,
                CreatedAt = DateTime.Now
            };

            _allGames.Add(game);

            _gameLibrary.SaveGames(_allGames);
            UpdateGameCollections();
            RefreshGamesList();

            //MessageBox.Show("Игра добавлена в библиотеку.", "Добавление игры",
            //MessageBoxButton.OK, MessageBoxImage.Information);
            ShowNotification("Игра добавлена в библиотеку");

            ClearAddGameForm();
        }
        private void EditGameButton_Click(object sender, RoutedEventArgs e)
        {
            if (GamesListBox.SelectedItem is not GameEntry game)
            {
                MessageBox.Show("Выберите игру в списке, которую хотите редактировать.",
                    "Редактирование игры",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _editingGame = game;

            // Переключаемся на панель добавления/редактирования
            ShowPanel(AddGamePanel, "Редактировать игру");

            // Заполняем поля
            AddGameTitleTextBox.Text = game.Title;
            AddGamePathTextBox.Text = game.ExecutablePath;
            AddGameArgsTextBox.Text = game.Arguments;
            AddGamePlatformTextBox.Text = game.Platform;
            AddGameFavoriteCheckBox.IsChecked = game.IsFavorite;
            AddGameCoverTextBox.Text = game.CoverPath;

            // Меняем текст кнопки
            AddGameSaveButton.Content = "Сохранить изменения";
        }
        private void DeleteGameButton_Click(object sender, RoutedEventArgs e)
        {
         if (GamesListBox.SelectedItem is not GameEntry game)
             {
             //MessageBox.Show("Выберите игру в списке, которую хотите удалить.","Удаление игры",
             //MessageBoxButton.OK, MessageBoxImage.Information);
             return;
             }

             var result = MessageBox.Show($"Точно удалить игру \"{game.Title}\" из библиотеки?","Подтверждение удаления",
                 MessageBoxButton.YesNo,
                 MessageBoxImage.Warning);

             if (result != MessageBoxResult.Yes)
             return;

              // если именно её редактировали – выходим из режима
             if (_editingGame == game)
                 {
                 _editingGame = null;
                 AddGameSaveButton.Content = "Сохранить игру";
                 ClearAddGameForm();
                 AddGameCoverTextBox.Text = string.Empty;
            }

                 _allGames.Remove(game);
                 _gameLibrary.SaveGames(_allGames);

                 UpdateGameCollections();
                 RefreshGamesList();
                 ShowNotification("Игра удалена");
        }


        #endregion 

        #region Кнопка добавления игр
        private void AddGameBrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Выберите файл запуска игры",
                Filter = "Исполняемые файлы (*.exe)|*.exe|Все файлы (*.*)|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                AddGamePathTextBox.Text = dialog.FileName;

                // Если название пустое — подставим имя файла
                if (string.IsNullOrWhiteSpace(AddGameTitleTextBox.Text))
                {
                    AddGameTitleTextBox.Text = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);
                }
            }
        }
        #endregion

        #region Config

        private void LoadConfig()
        {
            if (!File.Exists(_configPath))
                return;

            try
            {
                var lines = File.ReadAllLines(_configPath);
                foreach (var raw in lines)
                {
                    var line = raw.Trim();
                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                        continue;

                    var parts = line.Split('=', 2);
                    if (parts.Length != 2)
                        continue;

                    var key = parts[0].Trim().ToLowerInvariant();
                    var value = parts[1].Trim();

                    switch (key)
                    {
                        case "theme":
                            if (Enum.TryParse<AppTheme>(value, out var theme))
                            {
                                _currentTheme = theme;
                                ApplyTheme(theme);
                                ThemeComboBox.SelectedIndex = theme == AppTheme.Xbox360 ? 0 : 1;
                            }
                            break;

                        case "gamepadenabled":
                            if (bool.TryParse(value, out var enabled))
                            {
                                _gamepadEnabled = enabled;
                                GamepadEnabledCheckBox.IsChecked = enabled;
                            }
                            break;

                        case "controllertype":
                            if (Enum.TryParse<ControllerType>(value, out var cType))
                            {
                                _controllerType = cType;
                            }
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось прочитать config.ini: {ex.Message}", "Ошибка конфигурации",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void SaveConfig()
        {
            try
            {
                var lines = new[]
                {
                    "# Конфигурация UnlimitedOC 1.6 WPF",
                    "theme=" + _currentTheme,
                    "gamepadEnabled=" + _gamepadEnabled,
                    "controllerType=" + _controllerType
                };
                File.WriteAllLines(_configPath, lines);
            }
            catch
            {
            }
        }

        #endregion

        #region Controller

        private void HookControllerEvents()
        {
            var cm = ControllerManager.Instance;

            // ВЕРТИКАЛЬ – вверх/вниз
            cm.NavigateUp += () => HandleVertical(-1);
            cm.NavigateDown += () => HandleVertical(1);

            // ГОРИЗОНТАЛЬ – влево/вправо
            cm.NavigateLeft += () => HandleHorizontal(-1);
            cm.NavigateRight += () => HandleHorizontal(1);

            // Подтверждение / назад
            cm.Confirm += HandleConfirm;
            cm.Back += HandleBack;

            // X / Y – доп. действия в списке игр
            cm.SpecialX += () =>
            {
                if (GamesPanel.Visibility == Visibility.Visible)
                    EditGameButton_Click(EditGameButton, new RoutedEventArgs());
            };

            cm.SpecialY += () =>
            {
                if (GamesPanel.Visibility == Visibility.Visible)
                    DeleteGameButton_Click(DeleteGameButton, new RoutedEventArgs());
            };
        }
        private bool IsFocusInMenu(FrameworkElement? focused)
        {
            return focused != null
                   && _menuButtons != null
                   && _menuButtons.Contains(focused);
        }


        private void UpdateControllerButtonsState()
        {
            ControllerAutoButton.IsChecked = _controllerType == ControllerType.Auto;
            ControllerXboxButton.IsChecked = _controllerType == ControllerType.Xbox;
            ControllerPsButton.IsChecked = _controllerType == ControllerType.PlayStation;
            ControllerSwitchButton.IsChecked = _controllerType == ControllerType.Switch;

            ControllerManager.Instance.SetControllerType(_controllerType);
            ControllerManager.Instance.SetEnabled(_gamepadEnabled);
        }

        private void UpdateGamepadUiForController()
        {
            var hint = ControllerMapping.GetHintText(_controllerType);

            if (GamepadHintSettings != null) GamepadHintSettings.Text = hint;
        }

        #endregion


        #region Theme

        private void ApplyTheme(AppTheme theme)
        {
            _currentTheme = theme;

            string themePath = theme == AppTheme.Xbox360 ? XboxThemePath : PS4ThemePath;

            var appResources = Application.Current.Resources;
            var existingThemeDicts = appResources.MergedDictionaries
                .Where(d => d.Source != null &&
                            d.Source.OriginalString.StartsWith("Themes/", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var d in existingThemeDicts)
            {
                appResources.MergedDictionaries.Remove(d);
            }

            try
            {
                var dict = new ResourceDictionary
                {
                    Source = new Uri(themePath, UriKind.Relative)
                };
                appResources.MergedDictionaries.Add(dict);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Не удалось применить тему: {ex.Message}", "Ошибка темы",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }

            SaveConfig();
        }

        private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded)
                return;

            var selectedItem = ThemeComboBox.SelectedItem as ComboBoxItem;
            if (selectedItem == null)
                return;

            var tag = (selectedItem.Tag as string) ?? "Xbox360";
            AppTheme theme = tag == "PS4" ? AppTheme.PS4 : AppTheme.Xbox360;
            ApplyTheme(theme);
        }

        #endregion

        #region Gamepad settings UI

        private void GamepadEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            _gamepadEnabled = GamepadEnabledCheckBox.IsChecked == true;
            ControllerManager.Instance.SetEnabled(_gamepadEnabled);
            SaveConfig();
        }

        private void ControllerAutoButton_Click(object sender, RoutedEventArgs e)
        {
            _controllerType = ControllerType.Auto;
            UpdateControllerButtonsState();
            UpdateGamepadUiForController();
            SaveConfig();
        }

        private void ControllerXboxButton_Click(object sender, RoutedEventArgs e)
        {
            _controllerType = ControllerType.Xbox;
            UpdateControllerButtonsState();
            UpdateGamepadUiForController();
            SaveConfig();
        }

        private void ControllerPsButton_Click(object sender, RoutedEventArgs e)
        {
            _controllerType = ControllerType.PlayStation;
            UpdateControllerButtonsState();
            UpdateGamepadUiForController();
            SaveConfig();
        }

        private void ControllerSwitchButton_Click(object sender, RoutedEventArgs e)
        {
            _controllerType = ControllerType.Switch;
            UpdateControllerButtonsState();
            UpdateGamepadUiForController();
            SaveConfig();
        }

        #endregion

        #region Navigation

        // Переключение пунктов левого меню
        private void MoveMenuSelection(int delta)
        {
            if (_menuButtons == null || _menuButtons.Length == 0)
                return;

            _menuIndex += delta;

            if (_menuIndex < 0)
                _menuIndex = _menuButtons.Length - 1;
            else if (_menuIndex >= _menuButtons.Length)
                _menuIndex = 0;

            var btn = _menuButtons[_menuIndex];
            btn.Focus();
        }

        /// <summary>
        /// Универсальная навигация для геймпада:
        /// если фокус в левом меню — крутим меню,
        /// иначе двигаем фокус по элементам внутри активной панели.
        /// </summary>
        private void HandleVertical(int delta)
        {
            var focused = Keyboard.FocusedElement as FrameworkElement;

            // Фокус на левом меню
            if (IsFocusInMenu(focused))
            {
                ExpandSidebar();      // меню развёрнуто
                MoveMenuSelection(delta);
                return;
            }

            // Фокус в правой части – сворачиваем меню и ходим по элементам
            CollapseSidebar();

            if (focused != null)
            {
                var direction = delta < 0
                    ? FocusNavigationDirection.Up
                    : FocusNavigationDirection.Down;

                focused.MoveFocus(new TraversalRequest(direction));
            }
            else if (_menuButtons != null && _menuButtons.Length > 0)
            {
                // Если вообще нет фокуса – вернём в меню
                ExpandSidebar();
                _menuButtons[_menuIndex].Focus();
            }
        }
        private void HandleHorizontal(int delta)
        {
            var focused = Keyboard.FocusedElement as FrameworkElement;

            // --- фокус в ЛЕВОМ МЕНЮ ---
            if (IsFocusInMenu(focused))
            {
                if (delta > 0)
                {
                    // ➡ из меню — уходим в активную панель
                    CollapseSidebar();
                    FocusFirstElementInActivePanel();
                }
                // ⬅ влево в меню — ничего не делаем
                return;
            }

            // --- фокус ПОТЕРЯН ---
            if (focused == null)
            {
                // возвращаемся в меню
                ExpandSidebar();
                if (_menuButtons != null && _menuButtons.Length > 0)
                    _menuButtons[_menuIndex].Focus();
                return;
            }

            // --- фокус в ПРАВОЙ ПАНЕЛИ (плитки / формы) ---
            if (delta > 0)
            {
                // ➡ ходим по элементам вправо
                CollapseSidebar();
                focused.MoveFocus(new TraversalRequest(FocusNavigationDirection.Right));
            }
            else // delta < 0  (влево)
            {
                // сначала пробуем сдвинуть фокус ВЛЕВО внутри правой части
                focused.MoveFocus(new TraversalRequest(FocusNavigationDirection.Left));

                var now = Keyboard.FocusedElement as FrameworkElement;

                if (IsFocusInMenu(now))
                {
                    // ушли за край и попали в меню → разворачиваем его
                    ExpandSidebar();
                    if (_menuButtons != null && _menuButtons.Length > 0)
                        _menuButtons[_menuIndex].Focus();
                }
                else
                {
                    // всё ещё в правой части → меню остаётся свёрнутым
                    CollapseSidebar();
                }
            }
        }



        private void HandleNavigateHorizontal(int delta)
        {
            var focused = Keyboard.FocusedElement as FrameworkElement;

            // --- Фокус в левом меню ---
            if (focused != null && _menuButtons != null && _menuButtons.Contains(focused))
            {
                if (delta > 0)
                {
                    // ➡ вправо из меню – уходим в активную панель
                    CollapseSidebar();
                    FocusFirstElementInActivePanel();
                }
                // ⬅ влево в меню – ничего не делаем
                return;
            }

            // --- Фокус в правой части ---
            if (focused != null)
            {
                if (delta < 0)
                {
                    // ⬅ назад в меню
                    ExpandSidebar();
                    if (_menuButtons != null && _menuButtons.Length > 0)
                        _menuButtons[_menuIndex].Focus();
                }
                else
                {
                    // ➡ двигаем фокус вправо по элементам (плитки)
                    focused.MoveFocus(new TraversalRequest(FocusNavigationDirection.Right));
                }
            }
            else
            {
                // если фокуса нет – вернуть его в меню
                ExpandSidebar();
                if (_menuButtons != null && _menuButtons.Length > 0)
                    _menuButtons[_menuIndex].Focus();
            }
        }

        private void FocusFirstElementInActivePanel()
        {
            FrameworkElement? panel =
                HomePanel.Visibility == Visibility.Visible ? HomePanel :
                GamesPanel.Visibility == Visibility.Visible ? GamesPanel :
                AddGamePanel.Visibility == Visibility.Visible ? AddGamePanel :
                SettingsPanel.Visibility == Visibility.Visible ? SettingsPanel :
                null;

            if (panel == null)
                return;

            // Пытаемся найти первый фокусируемый элемент
            bool focused = panel.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));

            // Если не получилось – вручную фокусируем первую плитку в списке игр
            if (!focused && GamesPanel.Visibility == Visibility.Visible && GamesListBox.Items.Count > 0)
            {
                if (GamesListBox.ItemContainerGenerator.ContainerFromIndex(0) is ListBoxItem item)
                    item.Focus();
            }
        }




        /// <summary>
        /// Кнопка подтверждения на геймпаде.
        /// Кликает текущую кнопку / плитку или активирует пункт меню.
        /// </summary>
        private void HandleConfirm()
        {
            var focused = Keyboard.FocusedElement;

            // Если в фокусе любая кнопка — просто жмём Click
            if (focused is ButtonBase btn)
            {
                btn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                return;
            }

            // Если в фокусе список игр — запускаем выбранную игру
            if (focused is ListBox listBox && listBox == GamesListBox)
            {
                if (listBox.SelectedItem is GameEntry game)
                {
                    LaunchGame(game);
                }
                return;
            }

            // Фолбэк: активируем текущий пункт меню
            if (_menuButtons != null && _menuButtons.Length > 0)
            {
                ActivateCurrent();
            }
        }

        /// <summary>
        /// Кнопка Back на геймпаде.
        /// </summary>
        private void HandleBack()
        {
            if (AddGamePanel.Visibility == Visibility.Visible)
            {
                // Из "Добавить игру" возвращаемся в список игр
                _menuIndex = 1;
                ExpandSidebar();
                ShowPanel(GamesPanel, "Игры");
                return;
            }

            if (SettingsPanel.Visibility == Visibility.Visible)
            {
                // Из настроек — на главную
                _menuIndex = 0;
                ExpandSidebar();
                ShowPanel(HomePanel, "Главная");
                return;
            }

            if (GamesPanel.Visibility == Visibility.Visible)
            {
                // Из списка игр — на главную
                _menuIndex = 0;
                ExpandSidebar();
                ShowPanel(HomePanel, "Главная");
                return;
            }

            // Если уже на главной — ничего не делаем (можно сделать Close(); если захочешь выход)
        }

        private void ActivateCurrent()
        {
            if (_menuButtons == null || _menuButtons.Length == 0)
                return;

            var btn = _menuButtons[_menuIndex];
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private void ShowPanel(FrameworkElement panelToShow, string title)
        {
            HomePanel.Visibility = Visibility.Collapsed;
            GamesPanel.Visibility = Visibility.Collapsed;
            AddGamePanel.Visibility = Visibility.Collapsed;
            SettingsPanel.Visibility = Visibility.Collapsed;

            panelToShow.Visibility = Visibility.Visible;
            PageTitleText.Text = title;

            // если переключили панель через левое меню – разворачиваем его
            ExpandSidebar();

            if (_menuButtons != null && _menuButtons.Length > 0)
            {
                _menuButtons[_menuIndex].Focus();
            }
        }

        #endregion


        #region Menu buttons

        private void HomeButton_Click(object sender, RoutedEventArgs e)
        {
            _menuIndex = 0;
            ShowPanel(HomePanel, "Главная");
        }

        private void GamesButton_Click(object sender, RoutedEventArgs e)
        {
            _menuIndex = 1;
            ShowPanel(GamesPanel, "Игры");
        }

        private void AddGameButton_Click(object sender, RoutedEventArgs e)
        {
            _menuIndex = 2;
            ShowPanel(AddGamePanel, "Добавить игру");
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            _menuIndex = 3;
            ShowPanel(SettingsPanel, "Настройки");
        }

        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            _menuIndex = 4;
            Close();
        }


        #endregion
    }
}
