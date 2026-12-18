using System;
using System.IO; // Нужен для работы с файлами (File, FileInfo, Path)
using System.Collections.Generic; // Нужен для List<string>
using System.Linq; // Нужен для .ToList() (превращение массива в список)

namespace SubtitleTool
{
    class Program
    {
        // =========================================================
        // ТОЧКА ВХОДА В ПРОГРАММУ
        // =========================================================
        static void Main()
        {
            // Бесконечный цикл, чтобы программа не закрывалась после одного действия
            while (true)
            {
                // Очищаем консоль перед каждым показом меню, чтобы был порядок
                Console.Clear();

                // Рисуем красивое меню
                Console.WriteLine("========================================");
                Console.WriteLine("    МУЛЬТИТУЛ ДЛЯ СУБТИТРОВ SRT -> VTT  ");
                Console.WriteLine("========================================");
                Console.WriteLine("1. Конвертировать один файл (очистка + сдвиг)");
                Console.WriteLine("2. Объединить несколько файлов");
                Console.WriteLine("3. Поиск и замена текста в файле");
                Console.WriteLine("0. Выход");
                Console.WriteLine("========================================");
                Console.Write("Выберите действие: ");

                // Читаем то, что ввел пользователь
                string choice = Console.ReadLine();

                // В зависимости от выбора вызываем нужный метод
                switch (choice)
                {
                    case "1":
                        ConvertSingleFile();
                        break;
                    case "2":
                        MergeFiles();
                        break;
                    case "3":
                        FindAndReplace();
                        break;
                    case "0":
                        return; // return в Main полностью закрывает программу
                    default:
                        Console.WriteLine("Неверный выбор. Нажмите Enter...");
                        Console.ReadLine(); // Пауза, чтобы пользователь прочитал ошибку
                        break;
                }
            }
        }

        // =========================================================
        // РЕЖИМ 1: КОНВЕРТАЦИЯ ОДНОГО ФАЙЛА
        // =========================================================
        static void ConvertSingleFile()
        {
            Console.Clear();
            Console.WriteLine("--- КОНВЕРТАЦИЯ SRT В VTT ---");
            Console.Write("Имя файла (Enter для subtitles.srt): ");

            string inputName = Console.ReadLine();

            // Если пользователь просто нажал Enter, берем имя по умолчанию
            if (string.IsNullOrWhiteSpace(inputName)) inputName = "subtitles.srt";

            // Проверяем, есть ли расширение .srt (игнорируя регистр: .SRT, .Srt и т.д.)
            if (!inputName.EndsWith(".srt", StringComparison.OrdinalIgnoreCase))
            {
                inputName += ".srt"; // Если нет, добавляем
            }

            // Проверяем, существует ли такой файл на диске
            if (!File.Exists(inputName))
            {
                Console.WriteLine($"Ошибка: Файл '{inputName}' не найден!");
                Console.ReadLine();
                return; // Выходим из метода, если файла нет
            }

            // Идем в метод, который спрашивает про сдвиг, и получаем число в миллисекундах
            int shiftMs = GetShiftFromUser();

            // Создаем объект FileInfo, чтобы узнать РЕАЛЬНОЕ имя файла (с правильным регистром)
            // Например, если ввели "mOvIe.SrT", он вернет "movie.srt", как записано на диске
            FileInfo fileInfo = new FileInfo(inputName);
            string realFileName = fileInfo.Name;

            // Читаем ВСЕ строки из файла в массив, а затем конвертируем его в список (List) через .ToList()
            List<string> srtLines = File.ReadAllLines(realFileName).ToList();

            // Отправляем строки на очистку и сдвиг времени
            List<string> cleanLines = ProcessLines(srtLines, shiftMs);

            // Формируем имя для нового файла: старое имя без расширения + "_converted.vtt"
            string outputName = Path.GetFileNameWithoutExtension(realFileName) + "_converted.vtt";

            // Записываем готовый список строк в новый файл
            File.WriteAllLines(outputName, cleanLines);

            Console.WriteLine($"\n✅ Успех! Файл '{realFileName}' сконвертирован.");
            Console.WriteLine($"Сохранено в: {Path.GetFullPath(outputName)}"); // Показываем полный путь
            Console.WriteLine("Нажмите Enter...");
            Console.ReadLine();
        }

        // =========================================================
        // РЕЖИМ 2: ОБЪЕДИНЕНИЕ ФАЙЛОВ
        // =========================================================
        static void MergeFiles()
        {
            Console.Clear();
            Console.WriteLine("--- ОБЪЕДИНЕНИЕ ФАЙЛОВ ---");
            Console.Write("Сколько файлов будем объединять? ");

            // Пытаемся превратить ввод в число. Если ввели не число или меньше 2 — выходим
            if (!int.TryParse(Console.ReadLine(), out int count) || count < 2)
            {
                Console.WriteLine("Нужно хотя бы 2 файла. Нажмите Enter...");
                Console.ReadLine();
                return;
            }

            // Создаем список для итогового файла. Сразу добавляем заголовок WEBVTT
            List<string> allLines = new List<string> { "WEBVTT", "" };

            // Счетчик для сквозной нумерации субтитров (1, 2, 3...)
            int currentBlockNumber = 1;

            // Переменная, которая копит время. Нужна, чтобы второй файл начался ПОСЛЕ первого
            long totalDurationMs = 0;

            // Цикл по количеству файлов
            for (int i = 0; i < count; i++)
            {
                Console.Write($"Введите имя файла {i + 1}: ");
                string name = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(name)) continue;

                // Проверка расширения
                if (!name.EndsWith(".srt", StringComparison.OrdinalIgnoreCase))
                    name += ".srt";

                // Проверка существования
                if (!File.Exists(name))
                {
                    Console.WriteLine($"Файл '{name}' не найден, пропускаем.");
                    continue;
                }

                FileInfo fi = new FileInfo(name);
                string realName = fi.Name;

                // Читаем файл
                string[] lines = File.ReadAllLines(realName);

                // Узнаем, сколько длится этот файл (ищем самое позднее время)
                long fileMaxTime = GetMaxTimeFromFile(lines);

                // Проходим по строкам файла
                foreach (string line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue; // Пропускаем пустые

                    if (line.Contains("-->")) // Если это строка со временем
                    {
                        // Если это не первый субтитр, добавляем пустую строку для отступа
                        if (allLines.Count > 2) allLines.Add("");

                        // Делим строку на время начала и конца
                        string[] times = line.Split(new string[] { " --> " }, StringSplitOptions.None);

                        // Сдвигаем время на totalDurationMs (на время всех предыдущих файлов)
                        string newStart = ShiftTimecode(times[0].Trim(), (int)totalDurationMs);
                        string newEnd = ShiftTimecode(times[1].Trim(), (int)totalDurationMs);

                        // Меняем запятую на точку и добавляем в итоговый список
                        allLines.Add($"{newStart} --> {newEnd}".Replace(",", "."));
                    }
                    else if (int.TryParse(line, out _)) // Если это строка с номером (1, 2, 3...)
                    {
                        // Заменяем старый номер на наш сквозной счетчик
                        allLines.Add(currentBlockNumber.ToString());
                        currentBlockNumber++;
                    }
                    else // Если это обычный текст субтитров
                    {
                        allLines.Add(line);
                    }
                }

                // После обработки файла добавляем его длительность к общему времени
                totalDurationMs += fileMaxTime;
                Console.WriteLine($"Файл '{realName}' успешно добавлен.");
            }

            // Сохраняем итоговый файл
            File.WriteAllLines("merged.vtt", allLines);
            Console.WriteLine($"\n✅ Успех! Объединенный файл сохранен как merged.vtt");
            Console.WriteLine($"Всего субтитров: {currentBlockNumber - 1}");
            Console.WriteLine("Нажмите Enter...");
            Console.ReadLine();
        }

        // =========================================================
        // РЕЖИМ 3: ПОИСК И ЗАМЕНА ТЕКСТА
        // =========================================================
        static void FindAndReplace()
        {
            Console.Clear();
            Console.WriteLine("--- ПОИСК И ЗАМЕНА ТЕКСТА ---");
            Console.Write("Имя файла: ");
            string name = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(name))
            {
                Console.WriteLine("Имя файла не может быть пустым.");
                Console.ReadLine();
                return;
            }

            if (!name.EndsWith(".srt", StringComparison.OrdinalIgnoreCase))
                name += ".srt";

            if (!File.Exists(name))
            {
                Console.WriteLine("Файл не найден!");
                Console.ReadLine();
                return;
            }

            FileInfo fi = new FileInfo(name);
            string realName = fi.Name;

            Console.Write("Что ищем? ");
            string search = Console.ReadLine();
            Console.Write("На что заменяем? ");
            string replace = Console.ReadLine();

            // Читаем файл в массив строк
            string[] lines = File.ReadAllLines(realName);
            int replaceCount = 0; // Счетчик замен

            // Проходим по всем строкам
            for (int i = 0; i < lines.Length; i++)
            {
                // Заменяем только если строка НЕ содержит "-->" (чтобы не сломать время)
                // и если в ней есть искомый текст
                if (!lines[i].Contains("-->") && lines[i].Contains(search))
                {
                    lines[i] = lines[i].Replace(search, replace);
                    replaceCount++;
                }
            }

            // Формируем имя файла с припиской _replaced
            string outName = Path.GetFileNameWithoutExtension(realName) + "_replaced.srt";
            File.WriteAllLines(outName, lines);

            Console.WriteLine($"\n✅ Успех! Заменено строк: {replaceCount}.");
            Console.WriteLine($"Сохранено в: {Path.GetFullPath(outName)}");
            Console.WriteLine("Нажмите Enter...");
            Console.ReadLine();
        }

        // =========================================================
        // ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ (вынесены отдельно, чтобы не мешали)
        // =========================================================

        // Метод, который спрашивает у пользователя параметры сдвига и возвращает миллисекунды
        static int GetShiftFromUser()
        {
            Console.WriteLine("\n--- НАСТРОЙКА СДВИГА ---");
            Console.WriteLine("1. Вперед (позже)");
            Console.WriteLine("2. Назад (раньше)");
            Console.WriteLine("0. Без сдвига");
            Console.Write("Выбор: ");

            string dirInput = Console.ReadLine();

            // Определяем направление: 1 (вперед), -1 (назад), 0 (без сдвига)
            int dir = 1;
            if (dirInput == "2") dir = -1;
            else if (dirInput == "0") dir = 0;

            Console.Write("Сдвиг в секундах (например, 1.5): ");
            // double.TryParse безопасно пытается превратить текст в число. Если не выйдет — вернет 0.
            if (!double.TryParse(Console.ReadLine(), out double sec)) sec = 0;

            // Переводим секунды в миллисекунды (1.5 * 1000 = 1500) и умножаем на направление
            return (int)(sec * 1000) * dir;
        }

        // Метод очистки пустых строк, замены запятых и сдвига времени
        static List<string> ProcessLines(List<string> lines, int shiftMs)
        {
            // Итоговый список, сразу добавляем заголовок
            List<string> result = new List<string> { "WEBVTT", "" };
            bool first = true; // Флаг для первого субтитра

            foreach (string line in lines)
            {
                // Пропускаем пустые строки
                if (string.IsNullOrWhiteSpace(line)) continue;

                if (line.Contains("-->")) // Если это таймкод
                {
                    // Добавляем пустую строку-разделитель между субтитрами (кроме первого)
                    if (!first) result.Add("");

                    // Делим на начало и конец
                    string[] times = line.Split(new string[] { " --> " }, StringSplitOptions.None);

                    // Сдвигаем оба времени
                    string start = ShiftTimecode(times[0].Trim(), shiftMs);
                    string end = ShiftTimecode(times[1].Trim(), shiftMs);

                    // Меняем запятую на точку и добавляем
                    result.Add($"{start} --> {end}".Replace(",", "."));
                    first = false;
                }
                else // Если это текст субтитра
                {
                    result.Add(line);
                }
            }
            return result;
        }

        // Главный математик: берет время, сдвигает и возвращает обратно в формате SRT
        static string ShiftTimecode(string timeStr, int shiftMs)
        {
            // timeStr выглядит как "00:01:02,500"
            // Делим по двоеточию: [0]="00", [1]="01", [2]="02,500"
            string[] parts = timeStr.Split(':');

            int hours = int.Parse(parts[0]);
            int minutes = int.Parse(parts[1]);

            // Делим последнюю часть по запятой: [0]="02", [1]="500"
            string[] secParts = parts[2].Split(',');
            int seconds = int.Parse(secParts[0]);
            int millis = int.Parse(secParts[1]);

            // Переводим ВСЁ в миллисекунды. 
            // 3600L — часы в секундах, 60L — минуты в секундах. L — чтобы избежать переполнения.
            long totalMs = (hours * 3600L + minutes * 60L + seconds) * 1000L + millis;

            // Прибавляем сдвиг (если сдвиг отрицательный, он вычтется)
            totalMs += shiftMs;

            // Если сдвинули так, что время стало отрицательным, ставим 0
            if (totalMs < 0) totalMs = 0;

            // Теперь раскладываем обратно
            // Делим на 3600000 (кол-во мс в 1 часе), остаток идет дальше
            long h = totalMs / 3600000;
            totalMs %= 3600000;

            long m = totalMs / 60000; // 60000 мс в минуте
            totalMs %= 60000;

            long s = totalMs / 1000; // 1000 мс в секунде
            long ms = totalMs % 1000; // остаток — миллисекунды

            // D2 и D3 означают "минимум 2 или 3 цифры", чтобы было 05, а не 5.
            return $"{h:D2}:{m:D2}:{s:D2},{ms:D3}";
        }

        // Метод для нахождения самого позднего времени в файле (чтобы знать его длительность)
        static long GetMaxTimeFromFile(string[] lines)
        {
            long maxMs = 0;

            foreach (string line in lines)
            {
                if (line.Contains("-->"))
                {
                    // Берем часть строки ПОСЛЕ стрелки (время окончания)
                    string endTime = line.Split(new string[] { " --> " }, StringSplitOptions.None)[1].Trim();

                    string[] parts = endTime.Split(':');
                    string[] secParts = parts[2].Split(',');

                    // Переводим в миллисекунды
                    long ms = (long.Parse(parts[0]) * 3600 + long.Parse(parts[1]) * 60 + long.Parse(secParts[0])) * 1000 + long.Parse(secParts[1]);

                    // Если это время больше предыдущего максимума, запоминаем его
                    if (ms > maxMs) maxMs = ms;
                }
            }
            return maxMs;
        }
    }
}