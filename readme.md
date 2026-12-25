# IP Widget

[Русское описание](#русский)

A small widget for the Windows 10 taskbar. It sits to the left of the tray and shows which IP address you have on the internet.

## What it shows

- IP address
- country: name or code, for example `PL`
- city
- provider

Each item can be shown or hidden in the settings.

The interface is in English or Russian. On the first start the language comes from the system: Russian for a Russian Windows, English otherwise. It can be changed in the settings.

## How to use

Download `IpWidget.exe` from [Releases](https://github.com/NagoyaKei/ip-win-widget/releases) and run it, no installation is needed. Right-click the widget to:

- refresh the data
- copy the IP
- start it with Windows
- open the settings
- exit

## Good to know

- The data is updated every 10 minutes and when the network changes, for example when a VPN is turned on.
- An internet connection is required: the data comes from ipwho.is.

## Colors

The colors of the icon, also the base for styling the application:

- `#6E56CF` - purple, background
- `#FFFFFF` - white, digits
- `#FFD60A` - yellow, dots

The source of the icon is `icon.svg`, the program embeds `icon.ico`.

## Build

Close the widget and run `build.cmd`.

The `desktop-version` folder contains the first version, with a window on the desktop.

---

## Русский

Небольшой виджет для панели задач Windows 10. Стоит слева от трея и показывает, под каким IP вы в интернете.

### Что показывает

- IP-адрес
- страну: название или код, например `PL`
- город
- провайдера

Каждый пункт можно включить или скрыть в настройках.

Интерфейс на английском или русском. При первом запуске язык берётся из системы: русский для русской Windows, иначе английский. Поменять можно в настройках.

### Как пользоваться

Скачать `IpWidget.exe` из [релизов](https://github.com/NagoyaKei/ip-win-widget/releases) и запустить, установка не нужна. Всё управление - по правому клику на виджете:

- обновить данные
- скопировать IP
- запускать вместе с Windows
- открыть настройки
- выйти

### Полезно знать

- Данные обновляются каждые 10 минут и при смене сети, например при включении VPN.
- Для работы нужен интернет: данные берутся с ipwho.is.

### Цвета

Цвета иконки, они же основа для оформления приложения:

- `#6E56CF` - фиолетовый, фон
- `#FFFFFF` - белый, цифры
- `#FFD60A` - жёлтый, точки

Исходник иконки - `icon.svg`, в программу встраивается `icon.ico`.

### Сборка

Закрыть виджет и запустить `build.cmd`.

В папке `desktop-version` лежит первая версия, с окном на рабочем столе.
