# Zapret Desktop

Русскоязычный лаунчер для Windows x64 с движком [Flowseal 2.0.0](https://github.com/Flowseal/zapret-discord-youtube/releases/tag/2.0.0). Независимый проект, созданный с помощью ИИ при участии человека.

**[Скачать ZIP для Windows](https://github.com/astroelrik-lgtm/zapret-desktop/releases/download/v1.0.0/Zapret-Desktop-1.0.0.zip)** · [Релизы](https://github.com/astroelrik-lgtm/zapret-desktop/releases) · [Сообщить об ошибке](https://github.com/astroelrik-lgtm/zapret-desktop/issues) · [Версия для Android](https://github.com/astroelrik-lgtm/zapret-mobile)

![Главное окно Zapret Desktop](docs/desktop.png)

## Первый запуск

1. Распакуйте весь архив в отдельную папку, доступную для записи. Оставьте папку Engines рядом с ZapretDesktop.exe.
2. Если другая копия Zapret уже работает, сначала остановите её. Запустите ZapretDesktop.exe.
3. Нажмите на пиксельный логотип Z или кнопку «Подключить». Windows запросит права администратора для запуска движка с WinDivert.
4. Оставьте автоподбор или выберите профиль вручную. Чтобы продолжить работу в фоне, сверните окно. Закрытие лаунчера останавливает запущенный им движок.

## Возможности

- 24 профиля Flowseal, быстрый автоподбор и отдельная полная проверка. Удачный профиль сохраняется для следующего запуска.
- Замеры времени HTTPS-ответа YouTube, Discord и Telegram. Доступность сайта не гарантирует работу видео, голосового чата или мессенджера.
- Список MTProxy для Telegram Desktop. Вставьте доверенную ссылку с ключом HEX, выберите сервер и подтвердите подключение в Telegram. Серверы в архив не включены. Настройки Telegram сохраняются независимо от лаунчера.
- Списки сайтов и исключений, игровой фильтр, журнал, трей и опциональный запуск при входе в Windows.
- Проверка обновлений Flowseal при запуске. Лаунчер сверяет SHA-256 ZIP с данными GitHub и сохраняет старую версию для отката.

Лаунчер не меняет внешний IP. На результат влияют сеть и провайдер. Не отправляйте папку Data в отчётах об ошибках.

## Сборка

Для сборки нужны Windows x64, .NET Framework 4.8 и PowerShell 7. В папке репозитория выполните команды ниже. Скрипт собирает лаунчер. Для работы нужен движок — скопируйте папку Engines из готового выпуска в app.

~~~powershell
New-Item -ItemType Directory -Force app
.\build.ps1
.\app\ZapretDesktop.exe --test
~~~

Проверка создаёт журнал tests.log и изображения интерфейса в app\Data. Манифест src/trusted.txt содержит контрольные суммы файлов встроенной версии.

## Компоненты

[Flowseal](https://github.com/Flowseal/zapret-discord-youtube) · [zapret2](https://github.com/bol-van/zapret2) · [WinDivert](https://github.com/basil00/WinDivert) · [Лицензии сторонних компонентов](FLOWSEAL-LICENSE.txt)
