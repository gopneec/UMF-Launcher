# UMF Launcher

**Universal Minecraft Features** — лаунчер для Minecraft Java Edition под Windows x64.

[Скачать для Windows](https://github.com/gopneec/UMF-Launcher/releases/latest) · [Сайт проекта](https://umf-launcher.poeticbat32769.chatgpt.site) · [Инструкция](README.txt)

![Раздел сборок в UMF Launcher](ui0.png)

## Возможности

- Создавайте отдельные сборки с Fabric, Forge, NeoForge или Quilt. У каждого профиля своя папка игры.
- Устанавливайте моды с Modrinth, добавляйте свои JAR, шейдеры и текстурпаки. Передавайте сборки в форматах `.mrpack` и `.atanor`.
- Рисуйте на 3D-модели скина, редактируйте оба слоя и сохраняйте палитры и проекты локально.
- В UMF World Creator создавайте карты до 4096 × 4096 блоков, размещайте постройки из `.litematic` и экспортируйте миры в Minecraft Java Edition.

## Запуск

1. Откройте [последний релиз](https://github.com/gopneec/UMF-Launcher/releases/latest), скачайте EXE и запустите его. Среда .NET уже включена.
2. В «Настройках» войдите через Microsoft или выберите офлайн-профиль. Для входа может понадобиться WebView2 Runtime.
3. Откройте «Сборки», нажмите «+» и выберите версии игры и загрузчика. Для первой установки нужен интернет.

Для игры без сети заранее выберите «Загрузить игру заранее» в настройках каждой сборки. Скины и плащи доступны при входе через Microsoft.

## Сборка из исходников

Понадобятся Windows x64 и .NET SDK 8. Выполните в корне репозитория

```powershell
dotnet publish Atanor.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o build
```

Готовый файл появится в папке `build`. Параметры тестирования, ограничения и расположение пользовательских данных описаны в [инструкции](README.txt).

## Сторонние компоненты

[Библиотеки](ThirdParty.txt) · [Шрифты Nunito](Nunito-OFL.txt) · [WebView2](WebView2-LICENSE.txt)

Независимый проект. Не связан с Mojang или Microsoft.

