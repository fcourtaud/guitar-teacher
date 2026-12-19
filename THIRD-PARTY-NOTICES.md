# Composants tiers

Guitar Teacher est sous licence AGPLv3 (`LICENSE`). Il utilise les composants suivants ; leurs licences sont compatibles avec la sienne.

| Composant | Rôle | Licence |
|---|---|---|
| JUCE 8 | Moteur audio (entrée/sortie, hébergement de plugins) | AGPLv3 (ou licence commerciale JUCE 8) |
| SDK ASIO de Steinberg | Pilotes audio ASIO | GPLv3 (option choisie ; ou licence Steinberg) |
| SDK VST3 de Steinberg (dans JUCE) | Hébergement de plugins VST3 | MIT |
| Catch2 | Tests du moteur (non livré) | BSL-1.0 |
| Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent, Avalonia.Fonts.Inter | Interface | MIT |
| CommunityToolkit.Mvvm | Interface (MVVM) | MIT |
| Velopack (et son `Update.exe`) | Installation et mises à jour | MIT |
| alphaTab | Lecture et rendu des partitions | MPL-2.0 |
| AlphaSkia | Rendu graphique d'alphaTab | BSD-3-Clause |
| Microsoft.Data.Sqlite, SQLitePCLRaw | Historique des séances | MIT, Apache-2.0 (SQLite : domaine public) |
| Anthropic (SDK .NET) | Transcription de partitions PDF | Apache-2.0 |
| ModelContextProtocol.AspNetCore | Serveur MCP de l'appli | Apache-2.0 |
| AvaloniaUI.DiagnosticsSupport | Outils de développement (builds Debug seulement, non livré) | Licence d'AvaloniaUI |
| xUnit | Tests de l'appli (non livré) | Apache-2.0 |
| Inter, Bricolage Grotesque, JetBrains Mono | Polices | SIL Open Font License 1.1 (`app/App/Assets/Fonts/OFL-*.txt`) |
| Notes de guitare FreePats (`installer/sons-freepats`) | Son de la partition par défaut | CC0 1.0 |

Guitar Rig, Kontakt et les pilotes des interfaces audio ne sont pas distribués : ils s'installent à part, avec leur propre licence.
