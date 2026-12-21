# Pulse

Монитор для второго экрана на Windows 11 x64. Показывает температуры CPU и GPU, в играх — FPS и 1% low, в рабочих программах — память и загрузку процесса.

**[Скачать MSI](https://github.com/SashaMelbourne/pulse/releases/download/v1.5.0/Pulse-1.5.0-setup-win-x64.msi)**　·　**[Portable ZIP](https://github.com/SashaMelbourne/pulse/releases/download/v1.5.0/Pulse-1.5.0-portable-win-x64.zip)**　·　[Видео · 51 с](https://github.com/SashaMelbourne/pulse/releases/download/v1.5.0/Pulse-overview.mp4)　·　[Все 16 видов](docs/README.md)

[![Pulse на рабочем столе Windows](docs/preview.webp)](https://github.com/SashaMelbourne/pulse/releases/download/v1.5.0/Pulse-overview.mp4)

Pulse сам ведёт локальные журналы. Добавлены [100 игр](GameCatalog.txt) и [53 рабочих приложения и рендерера](WorkApps.txt), включая Blender, Cinema 4D и After Effects.

### Первый запуск

Установи MSI или распакуй ZIP и открой `Pulse.exe`. Чтобы видеть температуру процессора (Intel или AMD Ryzen) и FPS, один раз подтверди запрос Windows. Служба Pulse Sensors и драйвер PawnIO входят в комплект и остаются на ПК при переносе ZIP.

**F1**, **G** или щелчок по блоку «Видеокарта» открывают диагностику. Если карт несколько, выбери нужную. Pulse запомнит выбор.

Нужны .NET Framework 4.8+ с WPF и видеодрайвер производителя. Pulse читает данные NVIDIA через NVML, AMD Radeon и Intel UHD/Arc — через встроенный LibreHardwareMonitor 0.9.6. Доступные показатели зависят от карты и драйвера.

Правый клик открывает меню. **V** меняет ориентацию, **B** включает компактный режим, **C** меняет тему, **J** переключает язык. В меню доступны русский, английский и упрощённый китайский.

[Руководство](Как%20пользоваться.txt)　·　[English](Guide.en.txt)　·　[简体中文](Guide.zh-CN.txt)　·　[Сборка](Сборка.txt)　·　[Компоненты](Лицензии/Компоненты.txt)

Автор — [Sasha Kovalev](https://github.com/SashaMelbourne)　·　[GitHub](https://github.com/SashaMelbourne/pulse)
