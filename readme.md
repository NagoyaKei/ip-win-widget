# IP Widget

[Русское описание](#русский)

A small widget for the Windows 10 taskbar. It sits to the left of the tray and shows which IP address you have on the internet.

## Screenshots

| | |
|---|---|
| Everything on | <img src="screenshots/widget-full.png" width="420" alt="Widget with IP, download speed, provider, flag, country and city"> |
| Light theme | <img src="screenshots/widget-light.png" width="420" alt="Widget on a light taskbar"> |
| Country code | <img src="screenshots/widget-code.png" width="420" alt="Widget with a country code"> |
| Without the flag | <img src="screenshots/widget-no-flag.png" width="420" alt="Widget without a flag"> |
| IP only | <img src="screenshots/widget-ip-only.png" width="420" alt="Widget with an IP address only"> |
| In Russian | <img src="screenshots/widget-russian.png" width="420" alt="Widget in Russian"> |

<img src="screenshots/settings.png" alt="Settings window">

The addresses and providers in the pictures are made up, the tray is drawn only as an example.

## What it shows

- IP address
- IPv6 address: in a tooltip when the mouse is over the IP address
- country: name or code, for example `PL`
- country flag
- city
- provider
- approximate download speed in Mbps, off by default. The IPv6 speed is separate and shown in the tooltip

Each item can be shown or hidden in the settings.

The interface is in English or Russian. On the first start the language comes from the system: Russian for a Russian Windows, English otherwise. It can be changed in the settings.

## How to use

Download `ip-win-widget.exe` from [Releases](https://github.com/NagoyaKei/ip-win-widget/releases) and run it, no installation is needed. Right-click the widget to:

- refresh the data
- copy the IP or IPv6 address
- start it with Windows
- open the settings
- exit

## Good to know

- The data is updated every 10 minutes and when the network changes, for example when a VPN is turned on.
- An internet connection is required: the data comes from ipwho.is, the flag pictures from flagcdn.com.
- The speed is measured at startup and when the IP changes, using Cloudflare servers. Each measurement uses up to 60 MB of traffic. While the speed is hidden, nothing is measured.

## Build

Close the widget and run `build.cmd`.

The `desktop-version` folder contains the first version, with a window on the desktop.

## License

[MIT](LICENSE)

---

## Русский

Небольшой виджет для панели задач Windows 10. Стоит слева от трея и показывает, под каким IP вы в интернете.

### Скриншоты

<img src="screenshots/widget-russian.png" width="420" alt="Виджет на русском">

Другие варианты и окно настроек - [выше](#screenshots).

### Что показывает

- IP-адрес
- адрес IPv6: в подсказке при наведении мыши на IP-адрес
- страну: название или код, например `PL`
- флаг страны
- город
- провайдера
- примерную скорость загрузки в Мбит/с, по умолчанию выключена. Скорость IPv6 измеряется отдельно и видна в подсказке

Каждый пункт можно включить или скрыть в настройках.

Интерфейс на английском или русском. При первом запуске язык берётся из системы: русский для русской Windows, иначе английский. Поменять можно в настройках.

### Как пользоваться

Скачать `ip-win-widget.exe` из [релизов](https://github.com/NagoyaKei/ip-win-widget/releases) и запустить, установка не нужна. Всё управление - по правому клику на виджете:

- обновить данные
- скопировать IP или адрес IPv6
- запускать вместе с Windows
- открыть настройки
- выйти

### Полезно знать

- Данные обновляются каждые 10 минут и при смене сети, например при включении VPN.
- Для работы нужен интернет: данные берутся с ipwho.is, картинки флагов - с flagcdn.com.
- Скорость измеряется при запуске и при смене IP через серверы Cloudflare. Один замер тратит до 60 МБ трафика. Пока скорость скрыта, замеров нет.

### Сборка

Закрыть виджет и запустить `build.cmd`.

В папке `desktop-version` лежит первая версия, с окном на рабочем столе.

### Лицензия

[MIT](LICENSE)
