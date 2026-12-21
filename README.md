# Pulse

Монитор для второго экрана на Windows 11 x64. Показывает температуры CPU и GPU, в играх — FPS и 1% low, в рабочих программах — память и загрузку процесса.

**[Скачать установщик](https://github.com/SashaMelbourne/pulse/releases/download/v1.6.0/Pulse-1.6.0-setup-win-x64.msi)**　·　**[Скачать архив](https://github.com/SashaMelbourne/pulse/releases/download/v1.6.0/Pulse-1.6.0-portable-win-x64.zip)**　·　[Видео · 51 с](https://github.com/SashaMelbourne/pulse/releases/download/v1.6.0/Pulse-overview.mp4)　·　[Все 16 видов](docs/README.md)

[![Pulse на рабочем столе Windows](docs/preview.webp)](https://github.com/SashaMelbourne/pulse/releases/download/v1.6.0/Pulse-overview.mp4)

Pulse сам ведёт локальные журналы. Добавлены [100 игр](GameCatalog.txt) и [53 рабочих приложения и рендерера](WorkApps.txt), включая Blender, Cinema 4D и After Effects.

### Первый запуск

Запусти установщик и открой Pulse из меню «Пуск». Если скачал архив, распакуй его и запусти `Pulse.exe`.

Для температуры процессора и FPS один раз разреши Windows установить датчики. Они входят в обе версии и остаются на компьютере при переносе папки.

### Обновления

Нажми **U** или выбери **Обновления** в меню. Pulse проверяет GitHub раз в сутки. Автопроверку можно отключить. Для установки нажми **Обновить и перезапустить** после завершения сеанса.

**Если у тебя версия 1.5.1 или более ранняя**, закрой Pulse и один раз запусти новый установщик поверх старой версии. Для переносной копии распакуй новый архив в ту же папку с заменой файлов. Настройки, список игр, логи и снимки сохранятся.

### Управление

**F1**, **G** или щелчок по блоку «Видеокарта» открывают диагностику. Если карт несколько, выбери нужную. Pulse запомнит выбор.

Нужны .NET Framework 4.8+ с WPF и видеодрайвер производителя. Pulse читает данные NVIDIA через NVML, AMD Radeon и Intel UHD/Arc — через встроенный LibreHardwareMonitor 0.9.6. Доступные показатели зависят от карты и драйвера.

Правый клик открывает меню. **V** меняет ориентацию, **B** включает компактный режим, **C** меняет тему, **J** переключает язык. В меню доступны русский, английский и упрощённый китайский.

[Руководство](Guide.ru.txt)　·　[English](Guide.en.txt)　·　[简体中文](Guide.zh-CN.txt)　·　[Сборка](Build.txt)　·　[Компоненты](Licenses/Components.txt)

Автор — [Sasha Kovalev](https://github.com/SashaMelbourne)
