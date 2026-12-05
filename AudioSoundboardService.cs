using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace KeyboardStreamDeck
{
    /// <summary>
    /// Phát âm thanh Soundboard (.mp3, .wav, .wma, .aac) qua WPF MediaPlayer.
    /// </summary>
    public static class AudioSoundboardService
    {
        private static readonly List<MediaPlayer> _activePlayers = new();

        public static void Play(string filePath, int volumePercent = 80, bool stopOthers = false)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("Audio file not found.", filePath);

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null) return;

            dispatcher.BeginInvoke(() =>
            {
                if (stopOthers)
                    StopAllInternal();

                var player = new MediaPlayer();
                player.Volume = Math.Clamp(volumePercent, 0, 100) / 100.0;
                player.MediaEnded += (_, _) =>
                {
                    _activePlayers.Remove(player);
                    player.Close();
                };
                player.MediaFailed += (_, _) =>
                {
                    _activePlayers.Remove(player);
                    player.Close();
                };

                _activePlayers.Add(player);
                player.Open(new Uri(Path.GetFullPath(filePath), UriKind.Absolute));
                player.Play();
            });
        }

        public static void StopAll()
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null) return;
            dispatcher.BeginInvoke(StopAllInternal);
        }

        private static void StopAllInternal()
        {
            foreach (var p in _activePlayers.ToArray())
            {
                try
                {
                    p.Stop();
                    p.Close();
                }
                catch { }
            }
            _activePlayers.Clear();
        }
    }
}
