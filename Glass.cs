using System.Windows.Media.Animation;
using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shapes;
using System.Collections.Generic;
using F = System.Windows.Forms;
using Path = System.IO.Path;

partial class Glass : Window
{
    static string cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lentive", "settings.txt");
    string[] prefs =
    {
        "0",
        "44",
        "2",
        "44",
        "",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Lentive"),
        "ru",
        "1",
        "1",
        "218",
        "0",
        "0",
        "1",
        "1"
    };
    static Brush B(string s)
    {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
    }

    static Brush mint = B("#6DE9C8"), white = B("#F6FAFB"), soft = B("#B2B2B4"), glass = B("#FF101820"), light = B("#16FFFFFF");
    static TextBlock T(string s, double size, Brush c)
    {
        return new TextBlock
        {
            Text = s,
            FontSize = size,
            Foreground = c,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 6, 0)
        };
    }

    static StackPanel Row(params UIElement[] elements)
    {
        var r = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };
        foreach (var e in elements)
            r.Children.Add(e);
        return r;
    }

    static Border Pill(UIElement e, Brush bg, double radius = 22)
    {
        return new Border
        {
            Child = e,
            CornerRadius = new CornerRadius(radius),
            Background = bg,
            BorderBrush = B("#0CFFFFFF"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(7, 5, 7, 5)
        };
    }

    static Border Btn(string s, Action click, bool primary = false)
    {
        var t = T(s, 14, primary ? glass : white);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        t.FontWeight = FontWeights.SemiBold;
        var b = Pill(t, primary ? mint : light);
        b.Height = 34;
        b.CornerRadius = new CornerRadius(11);
        b.Padding = new Thickness(6, 1, 6, 1);
        t.FontSize = 13;
        t.FontWeight = FontWeights.Normal;
        b.Margin = new Thickness(3);
        b.Cursor = Cursors.Hand;
        b.MouseEnter += delegate
        {
            b.BorderBrush = mint;
            var win = Window.GetWindow(b) as Glass;
            if (win != null && win.prefs[7] == "1")
                b.BeginAnimation(OpacityProperty, new DoubleAnimation(.76, 1, TimeSpan.FromMilliseconds(140)));
        };
        b.MouseLeave += delegate
        {
            b.BorderBrush = B("#0CFFFFFF");
        };
        b.MouseLeftButtonDown += (o, e) =>
        {
            e.Handled = true;
            click();
        };
        return b;
    }

    static string KeyName(int m, int k)
    {
        return ((m & 2) > 0 ? "Ctrl + " : "") + ((m & 1) > 0 ? "Alt + " : "") + ((m & 4) > 0 ? "Shift + " : "") + (k == 44 ? "Print Screen" : KeyInterop.KeyFromVirtualKey(k).ToString());
    }

    int listening = -1;
    Border[] buttons = new Border[2];
    void refresh()
    {
        for (int i = 0; i < 2; i++)
            ((TextBlock)buttons[i].Child).Text = i == listening ? "Нажмите клавиши…" : KeyName(int.Parse(prefs[i * 2]), int.Parse(prefs[i * 2 + 1]));
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string AppPath
    {
        get
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Lentive.exe");
        }
    }

    static string StartupLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Lentive.lnk"); } }
    static void WriteStartupLink()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic link = null;
        try
        {
            link = shell.CreateShortcut(StartupLink);
            link.TargetPath = AppPath;
            link.WorkingDirectory = Path.GetDirectoryName(AppPath);
            link.Description = "Lentive";
            link.Save();
        }
        finally
        {
            if (link != null) Marshal.FinalReleaseComObject(link);
            Marshal.FinalReleaseComObject(shell);
        }
    }

    bool startup, initialStartup, canReadStartup;
    static bool IsStartupEnabled()
    {
        if (File.Exists(StartupLink)) return true;
        using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
        {
            string value = key == null ? null : key.GetValue("Lentive") as string;
            return value != null && string.Equals(value.Trim().Trim('"'), AppPath, StringComparison.OrdinalIgnoreCase);
        }
    }

    bool ApplyStartup()
    {
        if (!canReadStartup || (startup == initialStartup && (!startup || File.Exists(StartupLink))))
            return true;
        try
        {
            if (startup && !File.Exists(AppPath))
            {
                MessageBox.Show(this, "Положите оба файла Lentive в одну папку и повторите попытку.", "Lentive");
                return false;
            }

            if (startup) WriteStartupLink();
            else File.Delete(StartupLink);

            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                if (key != null) key.DeleteValue("Lentive", false);

            if (IsStartupEnabled() != startup)
                throw new IOException();
            initialStartup = startup;
            return true;
        }
        catch (Exception)
        {
            MessageBox.Show(this, "Windows не удалось изменить автозагрузку Lentive. Проверьте права текущей учётной записи.", "Lentive");
            return false;
        }
    }

    bool Persist()
    {
        if (prefs[0] == prefs[2] && prefs[1] == prefs[3])
        {
            MessageBox.Show("Выберите разные сочетания.");
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cfg));
            string tmp = cfg + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(tmp, prefs, new UTF8Encoding(false));
                if (File.Exists(cfg))
                    File.Replace(tmp, cfg, null);
                else
                    File.Move(tmp, cfg);
            }
            finally
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
        }
        catch (Exception)
        {
            MessageBox.Show(this, "Не удалось записать настройки. Проверьте доступ к папке " + Path.GetDirectoryName(cfg), "Lentive");
            return false;
        }

        return ApplyStartup();
    }

    ProcessStartInfo destination;

    // Close the modal window before the editor hands off focus to another application.
    void Navigate(ProcessStartInfo target)
    {
        if (installing || !Persist()) return;
        if (nested)
        {
            destination = target;
            DialogResult = true;
            return;
        }
        LaunchOutside(target);
    }

    bool LaunchOutside(ProcessStartInfo target)
    {
        bool wasTopmost = Topmost;
        Topmost = false;
        Hide();
        try
        {
            using (var launched = Process.Start(target)) { }
        }
        catch (Exception)
        {
            Topmost = wasTopmost;
            Show();
            Activate();
            const string error = "Не удалось открыть приложение. Проверьте настройки Windows.";
            if (bar == null)
                MessageBox.Show(this, error, "Lentive");
            else
                Status(error);
            return false;
        }
        Close();
        return true;
    }

    Button ExternalButton(string label, Action action)
    {
        var face = Pill(T(label, 13, white), light, 11);
        ((TextBlock)face.Child).HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Button
        {
            Content = face, Height = 34, Margin = new Thickness(3),
            Cursor = Cursors.Hand, ClickMode = ClickMode.Release,
            Template = new ControlTemplate(typeof(Button))
            {
                VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
            }
        };
        b.MouseEnter += delegate { face.BorderBrush = mint; };
        b.MouseLeave += delegate { face.BorderBrush = B("#0CFFFFFF"); };
        b.Click += delegate { action(); };
        if (nested)
            b.ToolTip = "Настройки сохранятся. Текущий снимок закроется без сохранения.";
        return b;
    }

    void finish(int code)
    {
        if (code != 3 && !Persist())
            return;
        if (nested)
        {
            DialogResult = true;
            return;
        }

        Environment.ExitCode = code;
        Close();
    }

    void Reveal(UIElement e)
    {
        if (prefs[7] == "0" || !IsLoaded)
            return;
        var ease = new QuadraticEase
        {
            EasingMode = EasingMode.EaseOut
        };
        e.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(165)) { EasingFunction = ease });
        var t = new TranslateTransform();
        e.RenderTransform = t;
        t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
    }

    Border Setting(string title, UIElement right, string detail = "")
    {
        var grid = new Grid();
        var labels = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        labels.Children.Add(T(title, 14, white));
        if (detail != "")
            labels.Children.Add(T(detail, 12, soft));
        grid.Children.Add(labels);
        ((FrameworkElement)right).HorizontalAlignment = HorizontalAlignment.Right;
        grid.Children.Add(right);
        var b = Pill(grid, B("#08FFFFFF"), 6);
        b.BorderThickness = new Thickness(0);
        b.Margin = new Thickness(0, 0, 0, 6);
        b.Height = detail == "" ? 45 : 57;
        return b;
    }

    Border Toggle(int id)
    {
        return Toggle(() => prefs[id] == "1", on => prefs[id] = on ? "1" : "0");
    }

    Border Toggle(Func<bool> read, Action<bool> write)
    {
        var knob = new Ellipse
        {
            Width = 16,
            Height = 16
        };
        var b = Pill(knob, light, 13);
        b.Width = 43;
        b.Height = 24;
        b.Padding = new Thickness(4);
        b.Cursor = Cursors.Hand;
        b.Margin = new Thickness(6, 0, 6, 0);
        b.BorderThickness = new Thickness(0);
        Action update = () =>
        {
            bool on = read();
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            knob.Fill = on ? B("#161919") : white;
            b.Background = on ? mint : B("#565658");
        };
        update();
        b.MouseLeftButtonDown += (o, e) =>
        {
            e.Handled = true;
            write(!read());
            update();
            Reveal(knob);
        };
        return b;
    }

    Border appearancePreview;
    Border Options(int id, string[] names, string[] values)
    {
        var r = Row();
        Action update = () =>
        {
            for (int j = 0; j < names.Length; j++)
            {
                var b = (Border)r.Children[j];
                b.Background = values[j] == prefs[id] ? B("#59595B") : Brushes.Transparent;
                ((TextBlock)b.Child).Foreground = values[j] == prefs[id] ? white : soft;
            }
        };
        for (int i = 0; i < names.Length; i++)
        {
            int j = i;
            var b = Btn(names[i], () =>
            {
                prefs[id] = values[j];
                update();
            });
            b.Height = 29;
            b.Padding = new Thickness(7, 0, 7, 0);
            b.BorderThickness = new Thickness(0);
            r.Children.Add(b);
        }

        update();
        var c = Pill(r, B("#18FFFFFF"), 12);
        c.Padding = new Thickness(0);
        c.BorderThickness = new Thickness(0);
        return c;
    }

    TextBlock Section(string s)
    {
        var t = T(s, 13, soft);
        t.FontWeight = FontWeights.SemiBold;
        t.Margin = new Thickness(4, 14, 0, 9);
        return t;
    }

    void Settings()
    {
        try
        {
            initialStartup = startup = IsStartupEnabled();
            canReadStartup = true;
        }
        catch (Exception)
        {
            canReadStartup = false;
        }

        Width = Math.Min(732, SystemParameters.WorkArea.Width - 12);
        Height = Math.Min(626, SystemParameters.WorkArea.Height - 12);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        var accent = mint;
        var layout = new StackPanel
        {
            Width = 732,
            Height = 626
        };
        var bg = new LinearGradientBrush(Color.FromArgb(245, 44, 43, 43), Color.FromArgb(251, 21, 21, 23), 72);
        var shell = Pill(new Viewbox { Child = layout }, bg, 24);
        shell.Padding = new Thickness(0);
        shell.BorderBrush = B("#30FFFFFF");
        Content = shell;
        var main = new StackPanel
        {
            Margin = new Thickness(28, 18, 28, 12)
        };
        layout.Children.Add(main);
        var logo = new BitmapImage();
        using (var stream = typeof(Glass).Assembly.GetManifestResourceStream("logo.png"))
        {
            logo.BeginInit();
            logo.CacheOption = BitmapCacheOption.OnLoad;
            logo.DecodePixelWidth = 460;
            logo.StreamSource = stream;
            logo.EndInit();
        }

        var title = Row(new Image { Source = logo, Width = 153, Height = 55 }, T(" /   Настройки", 15, soft));
        title.Width = 629;
        var close = Btn("×", () => finish(0));
        close.Width = 36;
        ((TextBlock)close.Child).FontSize = 21;
        main.Children.Add(Row(title, close));
        var nav = Row();
        nav.Margin = new Thickness(0, 10, 0, 0);
        main.Children.Add(nav);
        var content = new StackPanel
        {
            Height = 445
        };
        main.Children.Add(content);
        var foot = new Grid();
        var save = Btn(nested ? "Применить" : "Сохранить настройки", () => finish(0), true);
        save.Width = 166;
        save.Height = 40;
        save.Background = accent;
        save.HorizontalAlignment = HorizontalAlignment.Right;
        foot.Children.Add(save);
        if (!nested)
        {
            var quit = Btn("Завершить Lentive", () => finish(3));
            quit.Background = Brushes.Transparent;
            quit.HorizontalAlignment = HorizontalAlignment.Left;
            foot.Children.Add(quit);
        }
        else
            foot.Children.Add(T("Выделение и рисунки сохранятся", 13, soft));
        main.Children.Add(foot);
        Func<int, string, string, Border> tile = (idx, label, glyph) =>
        {
            var symbol = T(glyph, 24, accent);
            symbol.FontFamily = new FontFamily("Segoe MDL2 Assets");
            symbol.Width = 36;
            var text = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };
            var name = T(nested ? (idx == 0 ? "Область" : "Весь монитор") : label, 17, white);
            name.FontWeight = FontWeights.SemiBold;
            text.Children.Add(name);
            var keycap = T(KeyName(int.Parse(prefs[2 * idx]), int.Parse(prefs[2 * idx + 1])), 14, soft);
            keycap.Margin = new Thickness(6, 5, 0, 0);
            text.Children.Add(keycap);
            var block = new Grid();
            block.Children.Add(Row(symbol, text));
            var go = T(nested ? "" : "↗", 19, soft);
            go.HorizontalAlignment = HorizontalAlignment.Right;
            block.Children.Add(go);
            var card = Pill(block, new LinearGradientBrush(Color.FromArgb(34, 255, 255, 255), Color.FromArgb(8, 255, 255, 255), 20), 17);
            card.Padding = new Thickness(14, 4, 10, 4);
            card.Width = 331;
            card.Height = 94;
            card.Margin = new Thickness(idx == 0 ? 0 : 14, 19, 0, 0);
            card.BorderBrush = B("#22FFFFFF");
            if (!nested)
            {
                card.Cursor = Cursors.Hand;
                card.MouseEnter += delegate
                {
                    card.BorderBrush = accent;
                };
                card.MouseLeave += delegate
                {
                    card.BorderBrush = B("#22FFFFFF");
                };
                card.MouseLeftButtonDown += (o, e) =>
                {
                    e.Handled = true;
                    finish(idx + 1);
                };
            }

            return card;
        };
        for (int j = 0; j < 2; j++)
        {
            int i = j;
            buttons[i] = Btn("", () =>
            {
                listening = i;
                refresh();
            });
            buttons[i].Width = 223;
        }

        refresh();
        Action<KeyEventArgs> key = e =>
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (listening < 0 || k == Key.None)
                return;
            int vk = KeyInterop.VirtualKeyFromKey(k);
            if (vk >= 160 && vk <= 165 || vk == 91 || vk == 92)
                return;
            if (k != Key.Escape)
            {
                int m = (int)Keyboard.Modifiers & 7;
                if (m == 0 && vk != 44 && (vk < 112 || vk > 135))
                {
                    MessageBox.Show("Добавьте Ctrl, Shift или Alt.");
                    return;
                }

                prefs[listening * 2] = m.ToString();
                prefs[listening * 2 + 1] = vk.ToString();
            }

            listening = -1;
            refresh();
            e.Handled = true;
        };
        PreviewKeyDown += (o, e) => key(e);
        PreviewKeyUp += (o, e) =>
        {
            if (e.Key == Key.PrintScreen)
                key(e);
        };
        var names = new[]
        {
            "Снимки",
            "Панель",
            "Клавиши",
            "Текст",
            "Блюр",
            "Версия"
        };
        var icons = new[]
        {
            "\uE713",
            "\uE790",
            "\uE765",
            "\uE8C1",
            "\uEA18",
            "\uE895"
        };
        var tabs = new List<Border>();
        Action<int> page = id =>
        {
            listening = -1;
            refresh();
            content.Children.Clear();
            var c = content.Children;
            for (int i = 0; i < tabs.Count; i++)
            {
                tabs[i].BorderBrush = i == id ? accent : B("#24FFFFFF");
                tabs[i].Background = Brushes.Transparent;
                ((TextBlock)((StackPanel)tabs[i].Child).Children[0]).Foreground = i == id ? accent : soft;
            }

            if (id == 0)
            {
                c.Add(Row(tile(0, "Снять область", "\uE7A8"), tile(1, "Снять монитор", "\uE7F4")));
                c.Add(Section("Сохранение   ·   PNG без потерь"));
                var screens = F.Screen.AllScreens;
                int index = Array.FindIndex(screens, s => s.DeviceName == prefs[4]);
                if (index < 0)
                    prefs[4] = "";
                Border mon = null;
                Action show = () =>
                {
                    ((TextBlock)mon.Child).Text = index < 0 ? "Основной монитор    ⌄" : string.Format("Экран {0}    ·    {1} × {2}    ⌄", index + 1, screens[index].Bounds.Width, screens[index].Bounds.Height);
                };
                mon = Btn("", () =>
                {
                    index++;
                    if (index >= screens.Length)
                        index = -1;
                    prefs[4] = index < 0 ? "" : screens[index].DeviceName;
                    show();
                });
                show();
                c.Add(Setting("Монитор для быстрого снимка", mon));
                var path = T(prefs[5], 13, soft);
                path.Width = 249;
                path.TextTrimming = TextTrimming.CharacterEllipsis;
                path.ToolTip = prefs[5];
                c.Add(Setting("Папка снимков", Row(path, Btn("Изменить", () =>
                {
                    using (var f = new F.FolderBrowserDialog
                    {
                        SelectedPath = prefs[5]
                    }

                    )
                        if (f.ShowDialog() == F.DialogResult.OK)
                            path.ToolTip = path.Text = prefs[5] = f.SelectedPath;
                }), ExternalButton(nested ? "В папку ↗" : "↗", () =>
                {
                    try { Directory.CreateDirectory(prefs[5]); }
                    catch (Exception) { MessageBox.Show(this, "Не удалось открыть папку снимков.", "Lentive"); return; }
                    Navigate(new ProcessStartInfo("explorer.exe", "\"" + prefs[5] + "\"") { UseShellExecute = true });
                }))));
                c.Add(Section("Приложение"));
                if (canReadStartup)
                    c.Add(Setting("Запускать вместе с Windows", Toggle(() => startup, on => startup = on), "При входе в систему Lentive появится в трее"));
                else
                    c.Add(Setting("Автозагрузка", T("Нет доступа к настройкам Windows", 13, soft)));
                c.Add(Setting("Показывать подсказки", Toggle(8)));
            }

            if (id == 1)
                Appearance(content);
            if (id == 2)
            {
                c.Add(Section("Нажмите на сочетание и введите новое"));
                for (int i = 0; i < 2; i++)
                {
                    if (buttons[i].Parent != null)
                        ((Grid)buttons[i].Parent).Children.Remove(buttons[i]);
                    c.Add(Setting(i == 0 ? "Выделение области" : "Быстрый снимок", buttons[i]));
                }

                c.Add(Section("В редакторе"));
                c.Add(Setting("Копировать снимок или выбранный текст", T("Ctrl + C", 14, mint)));
                c.Add(Setting("Сохранить в папку   /   Сохранить как…", T("Enter   /   Ctrl + S", 14, soft)));
                c.Add(Setting("Отменить действие", T("Ctrl + Z", 14, soft)));
                c.Add(Setting("Добавить область", T("ПКМ + протянуть", 14, soft)));
                c.Add(Setting("Аварийный выход из редактора", T("Ctrl + Shift + F11", 14, accent)));
            }

            if (id == 3)
            {
                c.Add(Section("Распознавание на компьютере"));
                c.Add(Setting("Язык текста", Options(6, new[] { "Русский", "English" }, new[] { "ru", "en-US" })));
                c.Add(Section("Как скопировать фрагмент"));
                c.Add(Setting("1    Нажмите «Текст» и обведите строки на снимке.", new Border()));
                c.Add(Setting("2    Выделите нужные слова в появившемся поле.", new Border()));
                c.Add(Setting("3    Нажмите правую кнопку мыши или Ctrl + C.", new Border()));
            }

            if (id == 4)
            {
                c.Add(Section("Инструмент «Блюр»"));
                c.Add(Setting("Эффект по умолчанию", Options(10, new[] { "Размытие", "Мозаика", "Заливка" }, new[] { "0", "1", "2" })));
                c.Add(Setting("Для паролей и личных данных используйте заливку.", new Border(), "Размытые и пиксельные фрагменты иногда можно прочитать."));
                c.Add(Section("Обработка"));
                c.Add(Setting("Распознавание текста", T("Локально", 14, mint)));
                c.Add(Setting("Сохранение файлов", T("На компьютере", 14, soft)));
            }

            if (id == 5)
                UpdateSettings(content);
            Reveal(content);
        };
        for (int i = 0; i < names.Length; i++)
        {
            int k = i;
            var icon = T(icons[i], 16, soft);
            icon.FontFamily = new FontFamily("Segoe MDL2 Assets");
            var tab = Pill(Row(icon, T(names[i], 14, white)), Brushes.Transparent, 11);
            tab.Height = 40;
            tab.Width = 112;
            tab.Margin = new Thickness(0);
            tab.CornerRadius = new CornerRadius(0);
            tab.Padding = new Thickness(0);
            ((StackPanel)tab.Child).HorizontalAlignment = HorizontalAlignment.Center;
            tab.Cursor = Cursors.Hand;
            tab.BorderThickness = new Thickness(0, 0, 0, 2);
            tab.MouseLeftButtonDown += (o, e) =>
            {
                e.Handled = true;
                page(k);
            };
            tabs.Add(tab);
            nav.Children.Add(tab);
        }

        Closing += (o, e) =>
        {
            if (installing)
                e.Cancel = true;
        };
        page(openUpdates ? 5 : 0);
        Loaded += delegate
        {
            Reveal(layout);
        };
        title.MouseLeftButtonDown += delegate
        {
            if (Mouse.LeftButton == MouseButtonState.Pressed)
                DragMove();
        };
    }

    static readonly string[] shades =
    {
        "#6DE9C8",
        "#94C4FF",
        "#C0ACFF",
        "#FFA7CA",
        "#FFB393",
        "#FFDA78",
        "#ABED85",
        "#EDF0F4"
    };
    static readonly string[] surfaces =
    {
        "#1E1E1F",
        "#15263E",
        "#271F3C",
        "#391E2D",
        "#38251F",
        "#342C1C",
        "#22311E",
        "#27292C"
    };
    static readonly string[] shadeNames =
    {
        "Мята",
        "Небо",
        "Сирень",
        "Сакура",
        "Персик",
        "Мёд",
        "Лайм",
        "Серебро"
    };
    int ThemeIndex()
    {
        int v;
        return int.TryParse(prefs[11], out v) && v >= 0 && v < shades.Length ? v : 0;
    }

    void ApplyTheme()
    {
        ((SolidColorBrush)mint).Color = (Color)ColorConverter.ConvertFromString(shades[ThemeIndex()]);
        txt.Fill = B("#40" + shades[ThemeIndex()].Substring(1));
        if (bar != null)
        {
            bar.Background = PanelBrush();
            hint.Background = PanelBrush();
            for (int i = 0; i < tools.Count; i++)
                tools[i].Background = i == tool ? Tint() : light;
        }
    }

    Brush Tint()
    {
        return B("#46" + shades[ThemeIndex()].Substring(1));
    }

    Brush PanelBrush()
    {
        byte alpha;
        if (!byte.TryParse(prefs[9], out alpha))
            alpha = 218;
        Color rgb = (Color)ColorConverter.ConvertFromString(surfaces[ThemeIndex()]);
        rgb.A = alpha;
        return new SolidColorBrush(rgb);
    }

    void Appearance(StackPanel content)
    {
        var c = content.Children;
        c.Add(Section("Цвет панели и выделения"));
        var swatches = Row();
        var shade = T("", 14, white);
        var chips = new List<Border>();
        Action paint = () =>
        {
            int selected = ThemeIndex();
            shade.Text = shadeNames[selected];
            for (int i = 0; i < chips.Count; i++)
            {
                chips[i].BorderBrush = i == selected ? mint : Brushes.Transparent;
                ((TextBlock)((Border)chips[i].Child).Child).Text = i == selected ? "✓" : "";
            }

            if (appearancePreview != null)
                appearancePreview.Background = PanelBrush();
        };
        for (int i = 0; i < shades.Length; i++)
        {
            int id = i;
            var check = T("", 16, glass);
            check.Margin = new Thickness(0);
            check.FontWeight = FontWeights.Bold;
            check.HorizontalAlignment = HorizontalAlignment.Center;
            var fill = Pill(check, B(shades[i]), 18);
            fill.Padding = new Thickness(0);
            fill.BorderThickness = new Thickness(0);
            var chip = Pill(fill, Brushes.Transparent, 22);
            chip.Width = 39;
            chip.Height = 39;
            chip.Padding = new Thickness(3);
            chip.Margin = new Thickness(4, 0, 4, 0);
            chip.BorderThickness = new Thickness(2);
            chip.ToolTip = shadeNames[i];
            chip.Cursor = Cursors.Hand;
            chip.MouseLeftButtonDown += (o, e) =>
            {
                e.Handled = true;
                prefs[11] = id.ToString();
                ApplyTheme();
                paint();
                Reveal(appearancePreview);
            };
            chips.Add(chip);
            swatches.Children.Add(chip);
        }

        var palette = Setting("Оттенок", Row(shade, swatches));
        palette.Height = 58;
        c.Add(palette);
        var rail = new Grid
        {
            Width = 350,
            Height = 34,
            VerticalAlignment = VerticalAlignment.Center
        };
        var track = new Rectangle
        {
            Height = 5,
            RadiusX = 3,
            RadiusY = 3,
            Fill = B("#4FFFFFFF"),
            Margin = new Thickness(8, 0, 8, 0)
        };
        var progress = new Rectangle
        {
            Height = 5,
            RadiusX = 3,
            RadiusY = 3,
            Fill = mint,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(8, 0, 0, 0)
        };
        var thumb = new Ellipse
        {
            Width = 16,
            Height = 16,
            Fill = white,
            Stroke = mint,
            StrokeThickness = 2,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 90,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            IsMoveToPointEnabled = true,
            SmallChange = 1,
            LargeChange = 5,
            Opacity = 0,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            Height = 31
        };
        rail.Children.Add(track);
        rail.Children.Add(progress);
        rail.Children.Add(thumb);
        rail.Children.Add(slider);
        var value = T("", 14, white);
        value.Width = 50;
        value.TextAlignment = TextAlignment.Right;
        Action draw = () =>
        {
            double x = 334 * slider.Value / slider.Maximum;
            progress.Width = x;
            thumb.Margin = new Thickness(x, 0, 0, 0);
            value.Text = slider.Value.ToString("0") + " %";
            if (appearancePreview != null)
                appearancePreview.Background = PanelBrush();
        };
        slider.Value = Math.Round(100 - ((SolidColorBrush)PanelBrush()).Color.A * 100.0 / 255);
        slider.ValueChanged += delegate
        {
            prefs[9] = Math.Round(255 * (100 - slider.Value) / 100).ToString();
            draw();
        };
        Action<MouseEventArgs> slide = e =>
        {
            double x = e.GetPosition(rail).X;
            slider.Value = Math.Round(90 * Math.Max(0, Math.Min(1, (x - 8) / 334)));
        };
        rail.Background = Brushes.Transparent;
        rail.Cursor = Cursors.Hand;
        rail.PreviewMouseLeftButtonDown += (o, e) =>
        {
            e.Handled = true;
            slider.Focus();
            rail.CaptureMouse();
            slide(e);
        };
        rail.PreviewMouseMove += (o, e) =>
        {
            if (rail.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            {
                slide(e);
                e.Handled = true;
            }
        };
        rail.PreviewMouseLeftButtonUp += (o, e) =>
        {
            if (rail.IsMouseCaptured)
            {
                slide(e);
                rail.ReleaseMouseCapture();
                e.Handled = true;
            }
        };
        slider.PreviewMouseWheel += (o, e) =>
        {
            slider.Value += Math.Sign(e.Delta);
            e.Handled = true;
        };
        c.Add(Setting("Прозрачность", Row(rail, value)));
        c.Add(Section("Предпросмотр"));
        var preview = Pill(Row(T("✎   Перо       ↗   Стрелка       □   Рамка       Текст       Блюр", 14, white), Btn("Копировать", () =>
        {
        }, true)), PanelBrush(), 18);
        preview.HorizontalAlignment = HorizontalAlignment.Center;
        preview.VerticalAlignment = VerticalAlignment.Center;
        preview.IsHitTestVisible = false;
        appearancePreview = preview;
        var scene = new LinearGradientBrush();
        scene.StartPoint = new Point(0, .35);
        scene.EndPoint = new Point(1, .7);
        scene.GradientStops.Add(new GradientStop(Color.FromRgb(43, 55, 72), 0));
        scene.GradientStops.Add(new GradientStop(Color.FromRgb(108, 96, 132), .36));
        scene.GradientStops.Add(new GradientStop(Color.FromRgb(156, 123, 107), .68));
        scene.GradientStops.Add(new GradientStop(Color.FromRgb(45, 76, 80), 1));
        var sample = Pill(preview, scene, 14);
        sample.Height = 88;
        sample.Margin = new Thickness(0, 0, 0, 10);
        c.Add(sample);
        c.Add(Setting("Анимации", Toggle(7)));
        c.Add(Setting("Показывать подсказки", Toggle(8)));
        paint();
        draw();
    }

    [DllImport("user32.dll")]
    static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")]
    static extern bool EmptyClipboard();
    [DllImport("user32.dll")]
    static extern bool CloseClipboard();
    [DllImport("user32.dll")]
    static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("kernel32.dll")]
    static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
    [DllImport("kernel32.dll")]
    static extern IntPtr GlobalLock(IntPtr data);
    [DllImport("kernel32.dll")]
    static extern bool GlobalUnlock(IntPtr data);
    [DllImport("kernel32.dll")]
    static extern IntPtr GlobalFree(IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint RegisterClipboardFormat(string name);
    static byte[] EncodePng(BitmapSource pic)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(pic));
        using (var stream = new MemoryStream())
        {
            encoder.Save(stream);
            return stream.ToArray();
        }
    }

    static void AddPng(byte[] data)
    {
        uint id = RegisterClipboardFormat("PNG");
        if (id == 0)
            return;
        var mem = GlobalAlloc(2, (UIntPtr)data.Length);
        if (mem == IntPtr.Zero)
            return;
        try
        {
            var p = GlobalLock(mem);
            if (p == IntPtr.Zero)
                return;
            try
            {
                Marshal.Copy(data, 0, p, data.Length);
            }
            finally
            {
                GlobalUnlock(mem);
            }

            if (SetClipboardData(id, mem) != IntPtr.Zero)
                mem = IntPtr.Zero;
        }
        finally
        {
            if (mem != IntPtr.Zero)
                GlobalFree(mem);
        }
    }

    static byte[] Dib(BitmapSource pic)
    {
        var b = new FormatConvertedBitmap(pic, PixelFormats.Bgr32, null, 0);
        int row = b.PixelWidth * 4, height = b.PixelHeight;
        byte[] data = new byte[40 + height * row];
        using (var writer = new BinaryWriter(new MemoryStream(data)))
        {
            writer.Write(40);
            writer.Write(b.PixelWidth);
            writer.Write(height);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(0);
            writer.Write(row * height);
        }

        b.CopyPixels(data, row, 40);
        for (int i = 43; i < data.Length; i += 4)
            data[i] = 255;
        var temp = new byte[row];
        for (int i = 0; i < height / 2; i++)
        {
            int a = 40 + i * row, z = 40 + (height - i - 1) * row;
            Buffer.BlockCopy(data, a, temp, 0, row);
            Buffer.BlockCopy(data, z, data, a, row);
            Buffer.BlockCopy(temp, 0, data, z, row);
        }

        return data;
    }

    async System.Threading.Tasks.Task<bool> Publish(uint format, byte[] bytes, byte[] png = null)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var mem = GlobalAlloc(2, (UIntPtr)bytes.Length);
        if (mem == IntPtr.Zero)
            return false;
        try
        {
            var ptr = GlobalLock(mem);
            if (ptr == IntPtr.Zero)
                return false;
            try
            {
                Marshal.Copy(bytes, 0, ptr, bytes.Length);
            }
            finally
            {
                GlobalUnlock(mem);
            }

            for (int i = 0; i < 14 && IsVisible; i++)
            {
                if (OpenClipboard(hwnd))
                {
                    try
                    {
                        if (EmptyClipboard() && SetClipboardData(format, mem) != IntPtr.Zero)
                        {
                            mem = IntPtr.Zero;
                            if (png != null)
                                AddPng(png);
                            return true;
                        }
                    }
                    finally
                    {
                        CloseClipboard();
                    }
                }

                await System.Threading.Tasks.Task.Delay(24 + 8 * i);
            }

            return false;
        }
        finally
        {
            if (mem != IntPtr.Zero)
                GlobalFree(mem);
        }
    }

    void Status(string msg)
    {
        hint.Visibility = Visibility.Visible;
        note.Text = msg;
        hint.InvalidateMeasure();
        hint.UpdateLayout();
        hint.Measure(new Size(double.PositiveInfinity, 100));
        var s = ScreenBounds();
        Canvas.SetLeft(hint, s.Left - originX + (s.Width - hint.DesiredSize.Width) / 2);
    }

    System.Drawing.Rectangle ScreenBounds()
    {
        return F.Screen.FromPoint(new System.Drawing.Point(originX + (int)Math.Max(0, end.X - 1), originY + (int)Math.Max(0, end.Y - 1))).Bounds;
    }

    const string retry = "Буфер обмена занят. Повторите Ctrl+C.";
    bool nested;
    void Configure()
    {
        if (busy || drag)
            return;
        var g = new Glass
        {
            Owner = this,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Title = "Lentive",
            FontFamily = FontFamily,
            nested = true,
            prefs = (string[])prefs.Clone()
        };
        g.Settings();
        g.WindowStartupLocation = WindowStartupLocation.Manual;
        var bounds = ScreenBounds();
        var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
        g.Left = (bounds.Left + bounds.Width / 2) / scale - g.Width / 2;
        g.Top = (bounds.Top + bounds.Height / 2) / scale - g.Height / 2;
        g.ShowDialog();
        if (g.DialogResult == true)
        {
            prefs = g.prefs;
            effect = int.Parse(prefs[10]);
            savePng.ToolTip = "Выбрать имя и папку   ·   Ctrl+S\nEnter — сохранить в " + prefs[5];
            bar.Background = PanelBrush();
            hint.Background = PanelBrush();
            Dock();
        }

        ApplyTheme();
        if (g.destination != null)
        {
            LaunchOutside(g.destination);
            return;
        }
        Activate();
        if (words != null)
            words.Focus();
    }

    Border textPanel, menu;
    TextBox words;
    TextBlock textNote;
    int effect;
    void HideText()
    {
        if (textPanel != null)
        {
            root.Children.Remove(textPanel);
            textPanel = null;
            words = null;
        }

        txt.Visibility = Visibility.Hidden;
        sub = new Rect();
        Focus();
    }

    async void CopyWords()
    {
        if (busy || words == null)
            return;
        string s = words.SelectedText;
        if (s.Length == 0)
        {
            textNote.Text = "Выделите слова мышью или нажмите Ctrl+A";
            return;
        }

        busy = true;
        try
        {
            textNote.Text = await Publish(13, Encoding.Unicode.GetBytes(s + "\0")) ? "Текст скопирован" : retry;
        }
        catch
        {
            textNote.Text = retry;
        }
        finally
        {
            busy = false;
        }
    }

    void ShowText(string value)
    {
        var bounds = ScreenBounds();
        double left = bounds.Left - originX, top = bounds.Top - originY;
        double width = Math.Min(640, bounds.Width - 24);
        words = new TextBox
        {
            Text = value,
            FontSize = 18,
            FontFamily = FontFamily,
            Foreground = white,
            Background = B("#FF39393A"),
            CaretBrush = mint,
            SelectionBrush = mint,
            SelectionOpacity = .55,
            IsReadOnly = true,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 8, 10, 8),
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 156,
            MinHeight = 46,
            ContextMenu = null,
            Cursor = Cursors.IBeam,
            IsInactiveSelectionHighlightEnabled = true
        };
        words.PreviewMouseRightButtonDown += (o, e) =>
        {
            e.Handled = true;
            CopyWords();
        };
        words.SelectionChanged += delegate
        {
            if (words != null && textNote != null)
                textNote.Text = words.SelectionLength > 0 ? "ПКМ или Ctrl+C — скопировать выделенное" : "Выделите нужные слова мышью";
        };
        textNote = T("", 13, soft);
        var body = new StackPanel();
        var topRow = new Grid();
        topRow.Children.Add(textNote);
        var back = Btn("Готово", () =>
        {
            Select(0);
            Dock();
        });
        back.HorizontalAlignment = HorizontalAlignment.Right;
        var again = Btn("Другой масштаб", () =>
        {
            if (!busy)
                CopyText(!retryScale);
        });
        again.ToolTip = "Повторно распознать эту область с другим увеличением";
        var controls = Row(again, back);
        controls.HorizontalAlignment = HorizontalAlignment.Right;
        topRow.Children.Add(controls);
        body.Children.Add(topRow);
        body.Children.Add(words);
        textPanel = Pill(body, B("#FA242425"), 16);
        textPanel.Width = width;
        textPanel.Padding = new Thickness(12, 2, 12, 12);
        textPanel.Cursor = Cursors.Arrow;
        textPanel.MouseLeftButtonDown += (o, e) => e.Handled = true;
        root.Children.Add(textPanel);
        textPanel.Measure(new Size(width, 400));
        double height = textPanel.DesiredSize.Height;
        double y = sub.Bottom + 10;
        if (y + height > top + bounds.Height - 10)
            y = Math.Max(top + 8, sub.Top - height - 10);
        if (y + height > Canvas.GetTop(bar) && y < Canvas.GetTop(bar) + 65)
            y = Canvas.GetTop(bar) > top + height + 15 ? Canvas.GetTop(bar) - height - 8 : Canvas.GetTop(bar) + 67;
        At(textPanel, Math.Max(left + 10, Math.Min(left + bounds.Width - width - 10, sub.Left)), y);
        words.Focus();
        words.SelectAll();
        Reveal(textPanel);
        Status("Выберите слова    ·    Esc — к снимку");
    }

    void Effects()
    {
        if (menu.Visibility == Visibility.Visible)
        {
            menu.Visibility = Visibility.Collapsed;
            return;
        }

        Select(5);
        var stack = new StackPanel();
        menu.Child = stack;
        foreach (var label in new[]
        {
            "Сильное размытие",
            "Мозаика",
            "Сплошная заливка"
        }

        )
        {
            int k = stack.Children.Count;
            stack.Children.Add(Btn((k == effect ? "✓   " : "") + label, () =>
            {
                effect = k;
                menu.Visibility = Visibility.Collapsed;
                Info();
            }));
        }

        menu.Visibility = Visibility.Visible;
        menu.Measure(new Size(300, 300));
        At(menu, Canvas.GetLeft(bar) + bar.DesiredSize.Width * .45, Canvas.GetTop(bar) - menu.DesiredSize.Height > ScreenBounds().Top - originY ? Canvas.GetTop(bar) - menu.DesiredSize.Height - 5 : Canvas.GetTop(bar) + 62);
        Reveal(menu);
    }

    void Mask()
    {
        txt.Visibility = Visibility.Hidden;
        if (sub.Width < 2 || sub.Height < 2)
            return;
        int width = (int)sub.Width, height = (int)sub.Height;
        FrameworkElement item;
        if (effect == 2)
            item = new Rectangle
            {
                Fill = B("#222223")
            };
        else
        {
            var src = new FormatConvertedBitmap(VisibleCrop(sub), PixelFormats.Bgr32, null, 0);
            int tile = effect == 0 ? 32 : 17;
            int nx = Math.Max(1, width / tile), ny = Math.Max(1, height / tile);
            var down = new TransformedBitmap(src, new ScaleTransform((double)nx / width, (double)ny / height));
            var pixels = new byte[down.PixelWidth * down.PixelHeight * 4];
            down.CopyPixels(pixels, down.PixelWidth * 4, 0);
            var small = BitmapSource.Create(down.PixelWidth, down.PixelHeight, 96, 96, PixelFormats.Bgr32, null, pixels, down.PixelWidth * 4);
            var img = new Image
            {
                Source = small,
                Stretch = Stretch.Fill
            };
            RenderOptions.SetBitmapScalingMode(img, effect == 0 ? BitmapScalingMode.Linear : BitmapScalingMode.NearestNeighbor);
            item = img;
        }

        item.Width = width;
        item.Height = height;
        At(item, sub.X, sub.Y);
        ink.Children.Add(item);
        sub = new Rect();
    }

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern int GetMessageW(out MSG message, IntPtr hwnd, uint min, uint max);
    static void EmergencyExit()
    {
        // This thread stays responsive even if the WPF dispatcher stops processing events.
        if (!RegisterHotKey(IntPtr.Zero, 91, 0x4006, 0x7A))
            return;
        MSG msg;
        while (GetMessageW(out msg, IntPtr.Zero, 0, 0) > 0)
            if (msg.message == 0x312 && msg.wParam.ToInt32() == 91)
                Environment.Exit(0);
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--check")
        {
            Environment.ExitCode = BackgroundCheck();
            return;
        }

        SetProcessDPIAware();
        var app = new Application();
        app.DispatcherUnhandledException += (o, e) =>
        {
            e.Handled = true;
            // Do not display a modal dialog over a captured fullscreen window.
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cfg));
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(cfg), "last-error.log"), DateTime.Now.ToString("s") + " " + e.Exception.GetType().Name + Environment.NewLine + e.Exception.StackTrace);
            }
            catch
            {
            }

            Environment.Exit(0);
        };
        var g = new Glass
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            Title = "Lentive",
            FontFamily = new FontFamily("Segoe UI")
        };
        if (File.Exists(cfg))
        {
            var a = File.ReadAllLines(cfg);
            if (a.Length >= 7)
                Array.Copy(a, g.prefs, Math.Min(a.Length, g.prefs.Length));
        }

        g.ApplyTheme();
        if (args.Length == 2 && args[0] == "--saved")
            g.SavedNotice(args[1]);
        else if (args.Length == 0 || (args.Length == 1 && args[0] == "--updates"))
        {
            g.openUpdates = args.Length == 1;
            g.Settings();
        }
        else if (args.Length == 4)
            g.Editor(args);
        else
            return;
        app.Run(g);
    }

    Canvas root = new Canvas(), ink = new Canvas
    {
        IsHitTestVisible = false
    };
    System.Windows.Shapes.Path dim = new System.Windows.Shapes.Path
    {
        Fill = B("#87090909"),
        IsHitTestVisible = false
    };
    System.Windows.Shapes.Path frame = new System.Windows.Shapes.Path
    {
        Stroke = mint,
        StrokeThickness = 1,
        IsHitTestVisible = false
    };
    Rectangle txt = new Rectangle
    {
        Stroke = mint,
        Fill = B("#406DE9C8"),
        IsHitTestVisible = false
    };
    Rect area, sub, extra;
    bool adding;
    readonly List<Rect> regions = new List<Rect>();
    readonly Stack<int> checkpoints = new Stack<int>();
    Geometry Selected()
    {
        if (regions.Count == 0)
            return new RectangleGeometry(area);
        var group = new GeometryGroup
        {
            FillRule = FillRule.Nonzero
        };
        foreach (var part in regions)
            group.Children.Add(new RectangleGeometry(part));
        if (adding && extra.Width >= 2 && extra.Height >= 2)
            group.Children.Add(new RectangleGeometry(extra));
        return group;
    }

    void ResetRegions()
    {
        regions.Clear();
        checkpoints.Clear();
        adding = false;
        extra = new Rect();
    }

    void FinishExtra(bool commit)
    {
        if (!adding)
            return;
        if (commit && extra.Width >= 2 && extra.Height >= 2)
        {
            if (regions.Count == 0)
                regions.Add(area);
            regions.Add(extra);
            checkpoints.Push(ink.Children.Count);
            area.Union(extra);
        }

        adding = false;
        extra = new Rect();
        Shade();
        bar.Visibility = Visibility.Visible;
        Dock();
    }

    Point start, end;
    bool drag, busy;
    int tool = 0, w, h, thick = 4;
    Border bar, hint, swatch, savePng;
    TextBlock note, weight;
    List<Border> tools = new List<Border>();
    Brush color = B("#FF475C");
    Shape drawing;
    BitmapSource shot;
    BinaryReader input = new BinaryReader(Console.OpenStandardInput());
    Stream output = Console.OpenStandardOutput();
    static void At(UIElement el, double x, double y)
    {
        Canvas.SetLeft(el, x);
        Canvas.SetTop(el, y);
    }

    static void SizeBox(Rectangle el, Rect r)
    {
        At(el, r.X, r.Y);
        el.Width = r.Width;
        el.Height = r.Height;
    }

    void Shade()
    {
        var selected = Selected();
        dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, w, h)), selected);
        frame.Data = selected;
        ink.Clip = selected;
    }

    void Select(int k)
    {
        HideText();
        menu.Visibility = Visibility.Collapsed;
        tool = k;
        sub = new Rect();
        txt.Visibility = Visibility.Hidden;
        for (int i = 0; i < tools.Count; i++)
            tools[i].Background = k == i ? Tint() : light;
        Info();
    }

    void Info()
    {
        if (busy)
            return;
        note.Text = area.Width < 2 ? "Выделите область мышью    ·    Esc — выход" : tool == 0 ? (regions.Count > 1 ? regions.Count + " обл.   ·   " : "") + "ПКМ + протянуть — добавить область    ·    Ctrl+C — снимок    ·    Enter — PNG" : tool == 4 ? "Обведите строки мышью    ·    Ctrl+C — текст в поле" : tool == 5 ? new[]
        {
            "Размытие",
            "Мозаика",
            "Заливка"
        }[effect] + "    ·    Обведите данные    ·    Ctrl+C — снимок" : (int)area.Width + " × " + (int)area.Height + "    ·    Ctrl+C — снимок    ·    Enter — PNG    ·    Ctrl+Z — отмена";
        hint.Visibility = prefs[8] == "1" || tool == 4 ? Visibility.Visible : Visibility.Hidden;
    }

    void Dock()
    {
        Info();
        hint.Measure(new Size(double.PositiveInfinity, 100));
        bar.Measure(new Size(double.PositiveInfinity, 100));
        var screen = ScreenBounds();
        bar.LayoutTransform = Transform.Identity;
        bar.Measure(new Size(double.PositiveInfinity, 100));
        double left = screen.Left - originX, top = screen.Top - originY, bottom = top + screen.Height;
        double bw = bar.DesiredSize.Width;
        if (bw > screen.Width - 12)
        {
            bar.LayoutTransform = new ScaleTransform((screen.Width - 12) / bw, (screen.Width - 12) / bw);
            bw = screen.Width - 12;
        }

        At(bar, Math.Max(left + 4, Math.Min(left + screen.Width - bw - 4, area.Right - bw)), area.Bottom + 76 < bottom ? area.Bottom + 10 : area.Top > top + 76 ? area.Top - 70 : bottom - 70);
        At(hint, left + (screen.Width - hint.DesiredSize.Width) / 2, Canvas.GetTop(bar) < top + 74 ? bottom - 58 : top + 12);
    }

    int originX, originY;
    void Editor(string[] args)
    {
        new System.Threading.Thread(EmergencyExit)
        {
            IsBackground = true
        }.Start();
        originX = int.Parse(args[0]);
        originY = int.Parse(args[1]);
        w = int.Parse(args[2]);
        h = int.Parse(args[3]);
        var bytes = input.ReadBytes(w * h * 4);
        shot = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, bytes, w * 4);
        shot.Freeze();
        Topmost = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        root.Width = w;
        root.Height = h;
        root.Cursor = Cursors.Cross;
        Content = root;
        Left = 0;
        Top = 0;
        Width = w;
        Height = h;
        Loaded += delegate
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            double scale = HwndSource.FromHwnd(hwnd).CompositionTarget.TransformToDevice.M11;
            root.LayoutTransform = new ScaleTransform(1 / scale, 1 / scale);
            Left = originX / scale;
            Top = originY / scale;
            Width = w / scale;
            Height = h / scale;
            SetWindowPos(hwnd, new IntPtr(-1), originX, originY, w, h, 0);
        };
        Loaded += delegate
        {
            Activate();
            Focus();
        };
        root.Children.Add(new Image { Source = shot, Width = w, Height = h });
        root.Children.Add(dim);
        ink.Width = w;
        ink.Height = h;
        root.Children.Add(ink);
        root.Children.Add(frame);
        root.Children.Add(txt);
        note = T("", 15, white);
        var stripes = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(7, 0, 3, 0)
        };
        for (int i = 0; i < 3; i++)
            stripes.Children.Add(new Rectangle { Fill = mint, Height = 2, Width = 17, RadiusX = 1, RadiusY = 1, Margin = new Thickness(0, 2, 0, 1) });
        hint = Pill(Row(stripes, note), PanelBrush(), 15);
        hint.IsHitTestVisible = false;
        hint.Height = 42;
        root.Children.Add(hint);
        var row = Row();
        foreach (var s in new[]
        {
            "Область",
            "✎ Перо",
            "↗ Стрелка",
            "□ Рамка",
            "Текст",
            "Блюр  ⌄"
        }

        )
        {
            int k = tools.Count;
            var b = Btn(s, () =>
            {
                if (busy)
                    return;
                if (k == 5)
                    Effects();
                else
                {
                    Select(k);
                    Dock();
                }
            });
            tools.Add(b);
            row.Children.Add(b);
        }

        swatch = Btn("    ", () =>
        {
            using (var dlg = new F.ColorDialog
            {
                FullOpen = true,
                AnyColor = true,
                Color = System.Drawing.Color.FromArgb(((SolidColorBrush)color).Color.R, ((SolidColorBrush)color).Color.G, ((SolidColorBrush)color).Color.B)
            }

            )
            {
                Topmost = false;
                if (dlg.ShowDialog() == F.DialogResult.OK)
                    color = swatch.Background = new SolidColorBrush(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B));
                Topmost = true;
                Activate();
            }
        });
        swatch.Background = color;
        swatch.ToolTip = "Цвет RGB";
        row.Children.Add(swatch);
        weight = T("4 px", 13, soft);
        row.Children.Add(weight);
        row.Children.Add(Btn("↶", Undo));
        row.Children.Add(Btn("Копировать снимок", () => Save(true), true));
        var gear = Btn("\uE713", Configure);
        ((TextBlock)gear.Child).FontFamily = new FontFamily("Segoe MDL2 Assets");
        gear.ToolTip = "Настройки";
        row.Children.Add(gear);
        savePng = Btn("Сохранить PNG…", () => Save(false, true));
        savePng.ToolTip = "Выбрать имя и папку   ·   Ctrl+S\nEnter — сохранить в " + prefs[5];
        row.Children.Add(savePng);
        row.Children.Add(Btn("×", Close));
        effect = int.Parse(prefs[10]);
        menu = Pill(new StackPanel(), B("#F5272728"), 15);
        menu.Cursor = Cursors.Arrow;
        menu.MouseLeftButtonDown += (o, e) => e.Handled = true;
        root.Children.Add(menu);
        bar = Pill(row, PanelBrush(), 18);
        bar.Cursor = Cursors.Arrow;
        root.Children.Add(bar);
        bar.Visibility = Visibility.Hidden;
        bar.MouseLeftButtonDown += (o, e) => e.Handled = true;
        Select(0);
        Shade();
        var pos = F.Cursor.Position;
        end = new Point(pos.X - originX, pos.Y - originY);
        Dock();
        root.MouseRightButtonDown += (o, e) =>
        {
            if (tool != 0 || busy || drag || area.Width < 2 || area.Height < 2 || bar.IsMouseOver || menu.IsMouseOver)
                return;
            e.Handled = true;
            start = end = Snap(e.GetPosition(root));
            if (!root.CaptureMouse())
                return;
            adding = true;
            drag = true;
            extra = new Rect();
            if (regions.Count == 0)
                regions.Add(area);
            bar.Visibility = hint.Visibility = Visibility.Hidden;
        };
        root.MouseRightButtonUp += (o, e) =>
        {
            if (!drag || !adding)
                return;
            e.Handled = true;
            MoveTo(e.GetPosition(root));
            drag = false;
            root.ReleaseMouseCapture();
            FinishExtra(true);
            Reveal(bar);
        };
        root.MouseLeftButtonDown += (o, e) =>
        {
            if (busy || drag)
                return;
            if (menu.Visibility == Visibility.Visible)
            {
                menu.Visibility = Visibility.Collapsed;
                return;
            }

            if (tool != 0 && !Selected().FillContains(e.GetPosition(root)))
                return;
            HideText();
            start = end = Snap(e.GetPosition(root));
            if (tool != 0 && !area.Contains(start))
                return;
            bar.Visibility = hint.Visibility = Visibility.Hidden;
            if (tool == 0)
            {
                ResetRegions();
                ink.Children.Clear();
                area = new Rect();
                Shade();
            }

            if (tool >= 1 && tool <= 3)
            {
                drawing = tool == 1 ? (Shape)new Polyline
                {
                    Points = new PointCollection
                    {
                        start
                    }
                }

                : tool == 2 ? (Shape)new System.Windows.Shapes.Path() : new Rectangle();
                drawing.Stroke = color;
                drawing.StrokeThickness = thick;
                drawing.StrokeLineJoin = PenLineJoin.Round;
                drawing.StrokeStartLineCap = drawing.StrokeEndLineCap = PenLineCap.Round;
                ink.Children.Add(drawing);
            }

            // CaptureMouse can synchronously raise MouseMove. Publish the gesture only after capture.
            if (!root.CaptureMouse())
            {
                CancelGesture();
                return;
            }

            drag = true;
        };
        root.LostMouseCapture += delegate
        {
            if (drag && !root.IsMouseCaptured)
                CancelGesture();
        };
        root.MouseMove += (o, e) =>
        {
            if (drag)
                MoveTo(e.GetPosition(root));
        };
        root.MouseLeftButtonUp += (o, e) =>
        {
            if (!drag || adding)
                return;
            MoveTo(e.GetPosition(root));
            drag = false;
            root.ReleaseMouseCapture();
            drawing = null;
            if (area.Width < 2 || area.Height < 2)
            {
                area = new Rect();
                Shade();
            }
            else
                bar.Visibility = Visibility.Visible;
            if (tool == 5)
                Mask();
            Dock();
            Reveal(bar);
            if (tool == 4 && sub.Width >= 2 && sub.Height >= 2)
                CopyText();
        };
        MouseWheel += (o, e) =>
        {
            if (words != null || busy)
                return;
            int d = Math.Sign(e.Delta);
            thick = Math.Max(1, Math.Min(64, thick + d));
            weight.Text = thick + " px";
            if (drawing != null)
                drawing.StrokeThickness = thick;
            else if (tool == 3 && ink.Children.Count > 0 && ink.Children[ink.Children.Count - 1] is Rectangle && ((Rectangle)ink.Children[ink.Children.Count - 1]).Fill == null)
            {
                var r = (Rectangle)ink.Children[ink.Children.Count - 1];
                double a = Math.Max(-Math.Min(r.Width, r.Height) / 2 + 1, d * 4);
                At(r, Canvas.GetLeft(r) - a, Canvas.GetTop(r) - a);
                r.Width += 2 * a;
                r.Height += 2 * a;
            }
        };
        PreviewKeyDown += (o, e) =>
        {
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (busy || drag)
                {
                    Close();
                    return;
                }

                if (tool == 4 || menu.Visibility == Visibility.Visible)
                {
                    Select(0);
                    Dock();
                    return;
                }

                Close();
                return;
            }

            if (drag || busy)
            {
                e.Handled = true;
                return;
            }

            if (ctrl && e.Key == Key.C)
            {
                e.Handled = true;
                if (words != null)
                    CopyWords();
                else if (tool == 4)
                    Status("Обведите нужные строки мышью");
                else
                    Save(true);
                return;
            }

            if (words != null)
            {
                if (ctrl && e.Key == Key.A)
                {
                    words.SelectAll();
                    e.Handled = true;
                }

                return;
            }

            if (ctrl && e.Key == Key.Z)
                Undo();
            if (e.Key == Key.Enter || ctrl && e.Key == Key.S)
            {
                e.Handled = true;
                Save(false, e.Key == Key.S);
            }

            if (ctrl && e.Key == Key.A)
            {
                Select(0);
                ResetRegions();
                area = new Rect(0, 0, w, h);
                Shade();
                bar.Visibility = Visibility.Visible;
                Dock();
            }
        };
    }

    void CancelGesture()
    {
        drag = false;
        FinishExtra(false);
        if (drawing != null)
            ink.Children.Remove(drawing);
        drawing = null;
        if (root.IsMouseCaptured)
            root.ReleaseMouseCapture();
        sub = new Rect();
        txt.Visibility = Visibility.Hidden;
        bar.Visibility = area.Width >= 2 && area.Height >= 2 ? Visibility.Visible : Visibility.Hidden;
        Dock();
    }

    void Undo()
    {
        if (drag || busy)
            return;
        if (checkpoints.Count > 0 && ink.Children.Count <= checkpoints.Peek())
        {
            checkpoints.Pop();
            regions.RemoveAt(regions.Count - 1);
            area = regions[0];
            foreach (var part in regions)
                area.Union(part);
            Shade();
            Dock();
            return;
        }

        if (!drag && ink.Children.Count > 0)
            ink.Children.RemoveAt(ink.Children.Count - 1);
    }

    Point Snap(Point p)
    {
        Rect r = tool == 0 ? new Rect(0, 0, w, h) : area;
        return new Point(Math.Max(r.Left, Math.Min(r.Right, Math.Round(p.X))), Math.Max(r.Top, Math.Min(r.Bottom, Math.Round(p.Y))));
    }

    void MoveTo(Point p)
    {
        end = Snap(p);
        Rect r = new Rect(start, end);
        if (tool == 0)
        {
            if (adding)
                extra = r;
            else
                area = r;
            Shade();
        }

        if (tool == 1 && drawing is Polyline)
            ((Polyline)drawing).Points.Add(end);
        if (tool == 2 && drawing is System.Windows.Shapes.Path)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(start, false, false);
                c.LineTo(end, true, false);
                Vector v = start - end;
                if (v.Length > 0)
                {
                    double length = Math.Min(v.Length * .5, 12 + thick * 2);
                    v.Normalize();
                    v *= length;
                    Vector a = new Vector(-v.Y, v.X) * .48;
                    c.LineTo(end + v + a, true, false);
                    c.BeginFigure(end, false, false);
                    c.LineTo(end + v - a, true, false);
                }
            }

            ((System.Windows.Shapes.Path)drawing).Data = g;
        }

        if (tool == 3 && drawing is Rectangle)
            SizeBox((Rectangle)drawing, r);
        if (tool == 4 || tool == 5)
        {
            sub = r;
            SizeBox(txt, r);
            txt.Visibility = Visibility.Visible;
        }
    }

    BitmapSource Crop(Rect r)
    {
        return new CroppedBitmap(shot, new Int32Rect((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height));
    }

    BitmapSource VisibleCrop(Rect r)
    {
        if (ink.Children.Count == 0 && regions.Count < 2)
            return Crop(r);
        return new CroppedBitmap(Result(), new Int32Rect((int)(r.X - area.X), (int)(r.Y - area.Y), (int)r.Width, (int)r.Height));
    }

    BitmapSource Result()
    {
        var pic = Crop(area);
        if (ink.Children.Count == 0 && regions.Count < 2)
            return pic;
        ink.UpdateLayout();
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            var rect = new Rect(0, 0, area.Width, area.Height);
            if (regions.Count > 1)
            {
                var clip = Selected();
                clip.Transform = new TranslateTransform(-area.X, -area.Y);
                dc.PushClip(clip);
            }

            dc.DrawImage(pic, rect);
            dc.DrawRectangle(new VisualBrush(ink) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area, Stretch = Stretch.Fill }, null, rect);
            if (regions.Count > 1)
                dc.Pop();
        }

        var b = new RenderTargetBitmap(pic.PixelWidth, pic.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        b.Render(v);
        return b;
    }

    static void WritePng(BitmapSource pic, string destination, bool replace)
    {
        string directory = Path.GetDirectoryName(destination);
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, ".Lentive-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(pic));
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                encoder.Save(file);
                file.Flush(true);
                if (file.Length < 33)
                    throw new IOException();
            }

            if (replace && File.Exists(destination))
                File.Replace(temporary, destination, null);
            else
                File.Move(temporary, destination);
        }
        finally
        {
            try
            {
                File.Delete(temporary);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    string PickPng(string name)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Сохранить снимок",
            Filter = "Изображение PNG (*.png)|*.png",
            FileName = name,
            DefaultExt = ".png",
            AddExtension = true,
            OverwritePrompt = true,
            CheckPathExists = true,
            ValidateNames = true,
            RestoreDirectory = true,
            InitialDirectory = Directory.Exists(prefs[5]) ? prefs[5] : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };
        try
        {
            Topmost = false;
            return dialog.ShowDialog(this) == true ? dialog.FileName : null;
        }
        finally
        {
            Topmost = true;
            Activate();
        }
    }

    static void NotifySaved(string file)
    {
        try
        {
            var info = new ProcessStartInfo(typeof(Glass).Assembly.Location, "--saved \"" + file + "\"")
            {
                UseShellExecute = false
            };
            using (var p = Process.Start(info))
            {
            }
        }
        catch
        {
        }
    }

    [DllImport("user32.dll")]
    static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    void SavedNotice(string file)
    {
        SourceInitialized += delegate
        {
            SetWindowDisplayAffinity(new WindowInteropHelper(this).Handle, 0x11);
        };
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Width = 420;
        Height = 98;
        var work = SystemParameters.WorkArea;
        Left = work.Right - Width - 18;
        Top = work.Bottom - Height - 18;
        var col = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center
        };
        var title = T("✓   Снимок сохранён", 15, mint);
        title.FontWeight = FontWeights.SemiBold;
        col.Children.Add(title);
        foreach (var label in new[]
        {
            Path.GetFileName(file),
            Path.GetDirectoryName(file)
        }

        )
        {
            var t = T(label, 13, soft);
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.Width = 367;
            col.Children.Add(t);
        }

        var card = Pill(col, B("#FA222225"), 17);
        card.ToolTip = "Показать в папке";
        card.Cursor = Cursors.Hand;
        card.MouseLeftButtonUp += delegate
        {
            try
            {
                Process.Start("explorer.exe", "/select,\"" + file + "\"");
            }
            finally
            {
                Close();
            }
        };
        Content = card;
        Loaded += async delegate
        {
            Reveal(card);
            await System.Threading.Tasks.Task.Delay(3800);
            if (IsVisible)
                Close();
        };
    }

    async void Save(bool copy, bool choose = false)
    {
        if (busy || drag || area.Width < 2 || area.Height < 2)
            return;
        busy = true;
        try
        {
            if (copy)
            {
                var pic = Result();
                if (!await Publish(8, Dib(pic), regions.Count > 1 ? EncodePng(pic) : null))
                {
                    Status(retry);
                    return;
                }
            }
            else
            {
                string name = "Lentive-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png";
                string file = choose ? PickPng(name) : Path.Combine(prefs[5], name);
                if (string.IsNullOrEmpty(file))
                    return;
                if (!string.Equals(Path.GetExtension(file), ".png", StringComparison.OrdinalIgnoreCase))
                {
                    Status("Для снимка выберите расширение .png");
                    return;
                }

                WritePng(Result(), file, choose);
                NotifySaved(file);
            }

            Close();
        }
        catch (Exception e)
        {
            Status(copy ? "Не удалось скопировать снимок. Повторите Ctrl+C." : e is UnauthorizedAccessException ? "Нет доступа к папке. Нажмите Ctrl+S и выберите другую." : e is IOException ? "Не удалось записать файл. Проверьте место на диске или выберите другое имя." : "Не удалось сохранить снимок. Выберите другую папку через Ctrl+S.");
        }
        finally
        {
            busy = false;
        }
    }

    // Normalize only the OCR input. Exported pixels retain their original resolution and color.
    static BitmapSource Readable(BitmapSource source, bool alternate)
    {
        int width = source.PixelWidth, height = source.PixelHeight;
        int pad = 8, stride = width + 2 * pad;
        byte[] gray = new byte[stride * (height + 2 * pad)];
        var hist = new int[256];
        var row = new byte[width * 4];
        var b = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        for (int y = 0; y < height; y++)
        {
            b.CopyPixels(new Int32Rect(0, y, width, 1), row, row.Length, 0);
            for (int x = 0; x < width; x++)
            {
                int k = x * 4;
                int value = (row[k] * 29 + row[k + 1] * 150 + row[k + 2] * 77) >> 8;
                if (row[k + 3] == 0)
                    continue;
                gray[(y + pad) * stride + x + pad] = (byte)value;
                hist[value]++;
            }
        }

        int lo = 0, hi = 255, mode = 0, tail = width * height / 400;
        for (int i = 1; i < 256; i++)
            if (hist[i] > hist[mode])
                mode = i;
        for (int n = 0; lo < 255 && n + hist[lo] <= tail; lo++)
            n += hist[lo];
        for (int n = 0; hi > 0 && n + hist[hi] <= tail; hi--)
            n += hist[hi];
        if (hi - lo < 12)
        {
            lo = 0;
            hi = 255;
        }

        bool invert = mode < (lo + hi) / 2;
        if (!alternate && !invert && hi - lo >= 130 && height < 450)
        {
            double normal = Math.Min(4095.0 / Math.Max(width, height), 2.0);
            return new TransformedBitmap(source, new ScaleTransform(normal, normal));
        }

        var map = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            int v = Math.Min(255, Math.Max(0, (i - lo) * 255 / (hi - lo)));
            map[i] = (byte)(invert ? 255 - v : v);
        }

        for (int y = 0; y < height + pad * 2; y++)
            for (int x = 0; x < stride; x++)
            {
                int i = y * stride + x;
                gray[i] = (x < pad || x >= width + pad || y < pad || y >= height + pad) ? (byte)255 : map[gray[i]];
            }

        double scale = Math.Min(4095.0 / Math.Max(stride, height + pad * 2), alternate ? 3.25 : (invert && height < 540 ? 4 : 2));
        var original = BitmapSource.Create(stride, height + 2 * pad, 96, 96, PixelFormats.Gray8, null, gray, stride);
        return new FormatConvertedBitmap(new TransformedBitmap(original, new ScaleTransform(scale, scale)), PixelFormats.Bgra32, null, 0);
    }

    bool retryScale;
    async void CopyText(bool alternate = false)
    {
        if (drag || busy || area.Width < 2 || area.Height < 2)
            return;
        busy = true;
        Status("Распознаю текст…");
        try
        {
            var r = sub.Width >= 2 && sub.Height >= 2 ? sub : area;
            BitmapSource b = Readable(VisibleCrop(r), alternate);
            int x = b.PixelWidth, y = b.PixelHeight;
            byte[] p = new byte[x * y * 4];
            b.CopyPixels(p, x * 4, 0);
            for (int i = 3; i < p.Length; i += 4)
                p[i] = 255;
            string s = await System.Threading.Tasks.Task.Run(() =>
            {
                var header = Encoding.ASCII.GetBytes(x + " " + y + "\n");
                output.Write(header, 0, header.Length);
                output.Write(p, 0, p.Length);
                output.Flush();
                return Encoding.UTF8.GetString(input.ReadBytes(input.ReadInt32()));
            });
            if (!IsVisible)
                return;
            if (s.StartsWith("!ERROR!"))
                Status("Не удалось распознать текст. Проверьте язык.");
            else if (string.IsNullOrWhiteSpace(s))
            {
                retryScale = alternate;
                if (words == null && tool == 4)
                    ShowText("");
                if (words != null)
                    textNote.Text = "Текст не найден. Попробуйте другой масштаб.";
                Status("Можно обвести строки точнее");
            }
            else
            {
                if (tool == 4)
                {
                    retryScale = alternate;
                    if (words == null)
                        ShowText(s);
                    else
                    {
                        words.Text = s;
                        words.Focus();
                        words.SelectAll();
                        textNote.Text = "ПКМ или Ctrl+C — скопировать выделенное";
                        Status("Распознано повторно");
                    }
                }
            }
        }
        catch (Exception)
        {
            Status("Распознавание прервано. Повторите выделение.");
        }
        finally
        {
            busy = false;
        }
    }
}



