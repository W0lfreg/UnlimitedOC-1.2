using System;

namespace UnlimitedOC
{
    public class GameEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public string Title { get; set; } = string.Empty;

        // Путь к exe или к образу/файлу игры
        public string ExecutablePath { get; set; } = string.Empty;

        // Доп. аргументы командной строки (если нужны эмуляторы и т.п.)
        public string Arguments { get; set; } = string.Empty;

        // Обложка (пока не используем, но пригодится)
        public string CoverPath { get; set; } = string.Empty;

        // Тип/платформа: PC, Xbox, PS3, RPCS3, PCSX2 и т.п.
        public string Platform { get; set; } = string.Empty;

        // Для сортировок
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? LastPlayedAt { get; set; }
        public bool IsFavorite { get; set; } = false;
    }
}
