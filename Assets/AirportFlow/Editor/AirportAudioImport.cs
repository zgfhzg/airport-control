using System;
using UnityEditor;
using UnityEngine;

namespace AirportFlow.Editor
{
    internal sealed class AirportAudioImport : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/AirportFlow/Resources/AirportFlow/Audio/", StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            settings.loadType = name == "Music" || name == "Tension" ? AudioClipLoadType.Streaming :
                name == "Airfield" || name == "Engine" ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = .75f;
            importer.defaultSampleSettings = settings;
        }
    }
}
