using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace UnlimitedOC
{
    public class GameLibraryService
    {
        private readonly string _dataFolder;
        private readonly string _gamesFilePath;

        public GameLibraryService()
        {
            _dataFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");
            _gamesFilePath = Path.Combine(_dataFolder, "games.json");

            if (!Directory.Exists(_dataFolder))
                Directory.CreateDirectory(_dataFolder);
        }

        public List<GameEntry> LoadGames()
        {
            try
            {
                // Если файла ещё нет – просто возвращаем пустой список
                if (!File.Exists(_gamesFilePath))
                    return new List<GameEntry>();

                var json = File.ReadAllText(_gamesFilePath);
                var games = JsonSerializer.Deserialize<List<GameEntry>>(json);

                return games ?? new List<GameEntry>();
            }
            catch
            {
                // при ошибке – тоже пустой список
                return new List<GameEntry>();
            }
        }

        public void SaveGames(IEnumerable<GameEntry> games)
        {
            try
            {
                var options = new JsonSerializerOptions
                {
                    WriteIndented = true
                };

                var json = JsonSerializer.Serialize(games, options);
                File.WriteAllText(_gamesFilePath, json);
            }
            catch
            {
                // пока без обработки ошибок
            }
        }

        public IEnumerable<GameEntry> GetRecentGames(IEnumerable<GameEntry> games, int count)
        {
            return games
                .OrderByDescending(g => g.LastPlayedAt ?? g.CreatedAt)
                .Take(count);
        }

        public IEnumerable<GameEntry> GetRecentlyAdded(IEnumerable<GameEntry> games, int count)
        {
            return games
                .OrderByDescending(g => g.CreatedAt)
                .Take(count);
        }
        public IEnumerable<GameEntry> GetFavoriteGames(IEnumerable<GameEntry> games, int count)
        {
            // сначала избранные, если их мало – добиваем просто последними сыгранными
            var favorites = games.Where(g => g.IsFavorite).ToList();

            if (favorites.Count >= count)
                return favorites.Take(count);

            var rest = games
                .Where(g => !g.IsFavorite)
                .OrderByDescending(g => g.LastPlayedAt ?? g.CreatedAt)
                .Take(count - favorites.Count);

            return favorites.Concat(rest);
        }

        
    }
}
