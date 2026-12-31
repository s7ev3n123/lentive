using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

[assembly: AssemblyVersion("1.0.3.0")]
[assembly: AssemblyFileVersion("1.0.3.0")]
[assembly: AssemblyProduct("Lentive")]
partial class Glass
{
    const string Releases = "https://github.com/s7ev3n123/lentive/releases";
    const string Api = "https://api.github.com/repos/s7ev3n123/lentive/releases/latest";
    const string Archive = "Lentive-Windows-x64.zip";
    const int MaxDownload = 32 * 1024 * 1024;
    static readonly Version Installed = typeof(Glass).Assembly.GetName().Version;
    static string State
    {
        get
        {
            return Path.GetDirectoryName(cfg);
        }
    }

    static string Stamp
    {
        get
        {
            return Path.Combine(State, "last-check.txt");
        }
    }

    static string Skipped
    {
        get
        {
            return Path.Combine(State, "skipped.txt");
        }
    }

    public class Asset
    {
        public string name { get; set; }
        public string digest { get; set; }
        public string browser_download_url { get; set; }
        public string state { get; set; }
        public long size { get; set; }
    }

    public class Release
    {
        public string tag_name { get; set; }
        public string body { get; set; }
        public bool draft { get; set; }
        public bool prerelease { get; set; }
        public Asset[] assets { get; set; }

        [ScriptIgnore]
        public Version Number;
        [ScriptIgnore]
        public Asset Zip;
    }

    static Release ParseRelease(string json)
    {
        var rel = new JavaScriptSerializer().Deserialize<Release>(json);
        if (rel == null || rel.draft || rel.prerelease || !Regex.IsMatch(rel.tag_name ?? "", @"\Av?[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z"))
            throw new InvalidDataException("Ожидается стабильный релиз с тегом v1.2.3.");
        rel.Number = new Version(rel.tag_name.TrimStart('v') + ".0");
        rel.Zip = null;
        foreach (var file in rel.assets ?? new Asset[0])
        {
            if (file.name == Archive && file.state == "uploaded" && file.size > 0 && file.size <= MaxDownload && file.browser_download_url == Releases + "/download/" + rel.tag_name + "/" + Archive && Regex.IsMatch(file.digest ?? "", @"\Asha256:[a-fA-F0-9]{64}\z"))
            {
                rel.Zip = file;
                break;
            }
        }

        return rel;
    }

    static byte[] Fetch(string address, int limit)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }))
        {
            client.Timeout = TimeSpan.FromSeconds(25);
            client.MaxResponseContentBufferSize = limit;
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Lentive/" + Installed.ToString(3));
            var url = new Uri(address);
            for (int step = 0; step < 4; step++)
            {
                if (url.Scheme != "https" || !url.IsDefaultPort || (url.Host != "api.github.com" && url.Host != "github.com" && url.Host != "release-assets.githubusercontent.com" && url.Host != "objects.githubusercontent.com"))
                    throw new InvalidDataException("Неизвестный адрес загрузки.");
                using (var reply = client.GetAsync(url).GetAwaiter().GetResult())
                {
                    if ((int)reply.StatusCode >= 300 && (int)reply.StatusCode < 400 && reply.Headers.Location != null)
                    {
                        url = new Uri(url, reply.Headers.Location);
                        continue;
                    }

                    reply.EnsureSuccessStatusCode();
                    return reply.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                }
            }
        }

        throw new IOException("Слишком много перенаправлений.");
    }

    static Release Latest()
    {
        var release = ParseRelease(Encoding.UTF8.GetString(Fetch(Api, 1024 * 1024)));
        try
        {
            Directory.CreateDirectory(State);
            File.WriteAllText(Stamp, DateTime.UtcNow.Ticks.ToString());
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return release;
    }

    static int BackgroundCheck()
    {
        try
        {
            var flags = File.Exists(cfg) ? File.ReadAllLines(cfg) : new string[0];
            if (flags.Length > 12 && flags[12] == "0")
                return 0;
            if (File.Exists(Stamp))
            {
                var age = DateTime.UtcNow - File.GetLastWriteTimeUtc(Stamp);
                if (age >= TimeSpan.Zero && age < TimeSpan.FromDays(1))
                    return 0;
            }

            var rel = Latest();
            if (rel.Number <= Installed || rel.Zip == null || (flags.Length > 13 && flags[13] == "0"))
                return 0;
            if (File.Exists(Skipped) && File.ReadAllText(Skipped) == rel.tag_name)
                return 0;
            return 42;
        }
        catch
        {
            return 0;
        }
    }

    static readonly string[] Programs =
    {
        "Lentive.Editor.exe",
        "Lentive.exe"
    };
    static void ExtractVerified(Release release, byte[] archive, string stage)
    {
        if (release.Zip == null || archive.LongLength != release.Zip.size)
            throw new InvalidDataException("Размер архива не совпадает.");
        using (var sha = SHA256.Create())
        {
            string hash = BitConverter.ToString(sha.ComputeHash(archive)).Replace("-", "");
            if (!string.Equals("sha256:" + hash, release.Zip.digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Проверка SHA-256 не пройдена. Установка отменена.");
        }

        using (var zip = new ZipArchive(new MemoryStream(archive), ZipArchiveMode.Read))
        {
            foreach (string program in Programs)
            {
                var entry = zip.GetEntry("Lentive/" + program) ?? zip.GetEntry(program);
                if (entry == null || entry.Length < 1024 || entry.Length > MaxDownload)
                    throw new InvalidDataException("Неверный состав архива.");
                string file = Path.Combine(stage, program);
                using (var output = File.Open(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var input = entry.Open())
                {
                    var buffer = new byte[65536];
                    int count;
                    while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (output.Length + count > entry.Length)
                            throw new InvalidDataException("Повреждённый архив.");
                        output.Write(buffer, 0, count);
                    }

                    if (output.Length != entry.Length)
                        throw new InvalidDataException("Неполный файл.");
                }

                var v = FileVersionInfo.GetVersionInfo(file);
                if (new Version(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart, v.FilePrivatePart) != release.Number)
                    throw new InvalidDataException("Версия программы не совпадает с тегом GitHub.");
            }
        }
    }

    // Only the two verified binaries are replaced. Keep the originals in the application folder.
    static void ReplacePair(string folder, string stage)
    {
        int done = 0;
        try
        {
            foreach (string file in Programs)
            {
                var destination = Path.Combine(folder, file);
                File.Replace(Path.Combine(stage, file), destination, destination + ".previous");
                done++;
            }
        }
        catch
        {
            while (done > 0)
            {
                string target = Path.Combine(folder, Programs[--done]);
                File.Replace(target + ".previous", target, null);
            }

            throw;
        }
    }

    static void Install(Release rel)
    {
        if (rel.Number <= Installed || rel.Zip == null)
            throw new InvalidDataException("Нет новой совместимой версии.");
        var archive = Fetch(rel.Zip.browser_download_url, MaxDownload);
        string folder = AppDomain.CurrentDomain.BaseDirectory;
        string stage = Path.Combine(folder, ".lentive-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            ExtractVerified(rel, archive, stage);
            ReplacePair(folder, stage);
        }
        finally
        {
            try
            {
                foreach (var name in Programs)
                    File.Delete(Path.Combine(stage, name));
                Directory.Delete(stage);
            }
            catch
            {
            }
        }
    }

    bool openUpdates, installing, checking;
    Release available;
    TextBlock checkLabel;
    StackPanel offer;
    void UpdateSettings(StackPanel content)
    {
        var c = content.Children;
        c.Add(Section("GitHub Releases"));
        c.Add(Setting("Lentive  " + Installed.ToString(3), Btn("Проверить обновления", CheckNow, true)));
        c.Add(Setting("Автоматическая проверка", Toggle(12), "При запуске и затем раз в сутки"));
        c.Add(Setting("Уведомлять о новой версии", Toggle(13)));
        checkLabel = T(checking ? "Проверяю GitHub…" : "", 14, soft);
        checkLabel.Margin = new Thickness(5, 9, 0, 6);
        c.Add(checkLabel);
        offer = new StackPanel();
        c.Add(offer);
        c.Add(ExternalButton(nested ? "Закрыть снимок и открыть GitHub  ↗" : "История версий на GitHub  ↗",
            () => Navigate(new ProcessStartInfo(Releases) { UseShellExecute = true })));
        if (available != null)
            ShowRelease();
        else if (openUpdates)
        {
            openUpdates = false;
            CheckNow();
        }
        else if (!checking)
            checkLabel.Text = File.Exists(Stamp) ? "Последняя проверка   " + File.GetLastWriteTime(Stamp).ToString("dd.MM.yyyy  HH:mm") : "Проверка ещё не выполнялась";
    }

    async void CheckNow()
    {
        if (checking || installing)
            return;
        checking = true;
        checkLabel.Text = "Проверяю GitHub…";
        offer.Children.Clear();
        available = null;
        try
        {
            available = await Task.Run(() => Latest());
            if (IsVisible)
                ShowRelease();
        }
        catch (InvalidDataException ex)
        {
            checkLabel.Text = ex.Message;
        }
        catch
        {
            checkLabel.Text = "GitHub не отвечает. Проверьте подключение и повторите позже.";
        }
        finally
        {
            checking = false;
        }
    }

    void ShowRelease()
    {
        var rel = available;
        offer.Children.Clear();
        if (rel.Number <= Installed)
        {
            checkLabel.Text = rel.Number == Installed ? "Установлена последняя версия" : "Установленная версия новее опубликованной " + rel.tag_name;
            return;
        }

        checkLabel.Text = "Доступна Lentive " + rel.tag_name;
        if (rel.Zip == null)
        {
            checkLabel.Text += "  ·  Нет архива с контрольной суммой.";
            return;
        }

        var body = T((rel.body ?? "").Trim().TrimStart('#', ' '), 13, soft);
        body.TextWrapping = TextWrapping.Wrap;
        offer.Children.Add(new ScrollViewer { Content = body, Height = 65, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        if (nested)
        {
            offer.Children.Add(T("Завершите снимок и откройте «Версия» из трея для установки.", 13, mint));
            return;
        }

        offer.Children.Add(Row(Btn("Обновить и перезапустить", () => InstallConfirmed(rel), true), Btn("Позже", () =>
        {
            offer.Children.Clear();
            checkLabel.Text = "Установка отложена.";
        }), Btn("Пропустить версию", () =>
        {
            try
            {
                Directory.CreateDirectory(State);
                File.WriteAllText(Skipped, rel.tag_name);
                offer.Children.Clear();
                checkLabel.Text = "Уведомления о " + rel.tag_name + " отключены.";
            }
            catch
            {
                checkLabel.Text = "Не удалось сохранить выбор.";
            }
        })));
    }

    async void InstallConfirmed(Release rel)
    {
        if (installing || checking || nested || rel != available)
            return;
        if (!Persist())
            return;
        installing = true;
        IsEnabled = false;
        checkLabel.Text = "Загружаю и проверяю " + rel.tag_name + "…";
        try
        {
            await Task.Run(() => Install(rel));
            installing = false;
            Environment.ExitCode = 43;
            Close();
        }
        catch (InvalidDataException ex)
        {
            checkLabel.Text = ex.Message;
        }
        catch (UnauthorizedAccessException)
        {
            checkLabel.Text = "Нет прав на запись. Перенесите Lentive в доступную папку.";
        }
        catch (IOException)
        {
            checkLabel.Text = "Не удалось заменить файлы. Закройте другие окна Lentive и повторите.";
        }
        catch
        {
            checkLabel.Text = "Не удалось получить обновление. Повторите позже.";
        }
        finally
        {
            installing = false;
            if (IsVisible)
                IsEnabled = true;
        }
    }
}

