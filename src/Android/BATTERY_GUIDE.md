# Android battery settings for FocusManager

[English](#english) · [Русский](#русский)

## English

If FocusManager stops working in the background, check your phone's battery options for **FocusManager only**. If it works as expected, leave the current setting alone. A less restrictive setting may use more battery. It may let the app run in the background longer, but it does not confirm that a focus session or blocking is active.

1. Open your phone's **Settings** and search for **Battery optimization** or **App battery usage**. If you have a matching phone below, try the named menu as well.
2. Select **FocusManager** if it is listed. Change only an app-specific option, and only if you want to. Note the previous choice so you can restore it later.
3. If the menu is missing, the options don't match, or the phone only displays usage, stop there. The phone's background restrictions are unverified. Don't change a system-wide battery setting to compensate.

### Find the option for your phone

| Phone | Where to look |
| --- | --- |
| Samsung Galaxy | In **Battery** (on some models under **Device care**), look for **Background usage limits**, then **Never sleeping apps** or **Never auto sleeping apps**. Add only FocusManager if it appears. Samsung documents the Device care path on some Android 11–14 phones; other builds may differ. [Samsung support][samsung-us] · [Version notes][samsung-versions] |
| Xiaomi / HyperOS | On the Xiaomi 15 with HyperOS 2.0, Xiaomi shows an example of a per-app option under **Settings → Battery** for another app. Look there for FocusManager. Choose **No restrictions** only if offered for FocusManager. Other Xiaomi, MIUI or HyperOS versions may differ. [Xiaomi example][xiaomi-en] |
| OPPO / realme | On matching ColorOS 14/15 or realme UI 6/7 builds, look under **Battery → Power saving settings → App battery management**. If **Allow background activity** is available for FocusManager, you can choose it there. Older builds may use another menu. [OPPO support][oppo] · [realme support][realme] |
| Huawei | On compatible devices with the documented EMUI menu (11, 12, 13, 15 or 16), search **App launch**. If FocusManager appears, turn off **Manage automatically** just for it and choose **Run in background**. This does not establish FocusManager compatibility with other Huawei systems. [Huawei support][huawei-en] |
| vivo | Look under **Battery → Background power consumption management**. Review the background option for FocusManager if it exists. Some devices show usage only, with no switch you can change. Coverage varies by device and software. [vivo manual: usage][vivo-en] · [vivo manual: app controls][vivo-control] |
| Stock Android / Google Pixel | Try **Battery optimization**. On matching Pixel builds, you can also look under **Apps → See all apps → FocusManager → App battery usage**. Google recommends **Optimized** for battery life. The Pixel menu or background toggle alone does not confirm an exemption. [Pixel Help][pixel-en] |

**Limits:** Menu names vary by model, software version, region and language. This guide isn't confirmation that the setting is available for FocusManager on your phone. The standard Android exemption and manufacturer-specific controls are separate. A manufacturer may still interrupt the app, and force-stopping it can end background operation regardless of these settings. This reference does not change settings or verify that the app keeps running.

## Русский

Если FocusManager перестаёт работать в фоне, проверьте настройки батареи **только для FocusManager**. Если приложение работает как ожидается, оставьте текущую настройку. При менее строгом режиме заряд может расходоваться быстрее. Такой режим может продлить работу приложения в фоне, но не подтверждает, что сессия или блокировка активна.

1. Откройте **Настройки** телефона и поищите **Оптимизация батареи** или **Расход заряда батареи**. Если ниже указан ваш телефон с подходящей версией системы, попробуйте найти и этот раздел.
2. Выберите **FocusManager**, если он есть в списке. При желании измените настройку только для этого приложения. Запомните прежний вариант, чтобы при необходимости вернуть его.
3. Если раздела нет, пункты не совпадают или телефон показывает только расход заряда, ничего не меняйте. Ограничения фоновой работы на таком устройстве не проверены. Не отключайте энергосбережение для всего телефона.

### Где искать на вашем телефоне

| Телефон | Где искать |
| --- | --- |
| Samsung Galaxy | В разделе **Батарея** (на некоторых моделях внутри **Обслуживание устройства**) найдите **Ограничения в фоновом режиме**, затем **Не уходят в сон автоматически**. Добавьте только FocusManager, если он в списке. Samsung описывает путь через «Обслуживание устройства» для некоторых телефонов с Android 11–14; на других версиях меню может отличаться. [Поддержка Samsung][samsung-ru] · [Примечания о версиях][samsung-versions] |
| Xiaomi / HyperOS | Для Xiaomi 15 с HyperOS 2.0 Xiaomi показывает настройку отдельного приложения в разделе **Настройки → Батарея** на примере другого приложения. Поищите там FocusManager. Выбирайте **Без ограничений**, только если пункт доступен для FocusManager. На других версиях Xiaomi, MIUI и HyperOS меню может отличаться. [Пример Xiaomi][xiaomi-en] · [Русское название пункта][xiaomi-ru] |
| OPPO / realme | На подходящих версиях ColorOS 14/15 или realme UI 6/7 поищите **Батарея → Настройки энергосбережения → Управление расходом батареи приложений**. Если для FocusManager есть **Разрешить фоновую активность**, его можно выбрать. Названия здесь переведены для поиска; на телефоне они могут отличаться. [Поддержка OPPO][oppo] · [Поддержка realme][realme] |
| Huawei | На совместимом устройстве с описанным меню EMUI (11, 12, 13, 15 или 16) найдите **Запуск приложений**. Если FocusManager есть в списке, отключите **Автоматическое управление** только для него и выберите **Работа в фоновом режиме**. Это не подтверждает совместимость FocusManager с другими системами Huawei. [Поддержка Huawei][huawei-ru] |
| vivo | В разделе **Батарея** поищите **Управление энергопотреблением в фоновом режиме**. Проверьте настройку для FocusManager, если она есть. Иногда этот раздел показывает только расход заряда и не содержит переключателя. Это зависит от модели и версии ПО. [Руководство vivo: расход заряда][vivo-ru] · [Руководство vivo: настройки приложений][vivo-control] |
| Обычный Android / Google Pixel | Найдите **Оптимизация батареи**. На Pixel с таким меню можно также проверить **Приложения → Показать все приложения → FocusManager → Расход заряда батареи приложениями**. Чтобы экономить заряд, Google рекомендует режим **Оптимизировано**. Само меню Pixel или разрешение фоновой работы ещё не подтверждает исключение из оптимизации. [Справка Pixel][pixel-ru] |

**Ограничения:** Названия зависят от модели, версии ПО, региона и языка. Руководство не подтверждает наличие конкретной настройки для FocusManager на вашем телефоне. Стандартное исключение Android и настройки производителя действуют отдельно. Производитель по-прежнему может прервать работу приложения, а принудительная остановка может прекратить фоновую работу независимо от этих настроек. Справка не меняет настройки и не проверяет, продолжает ли работать приложение.

[samsung-us]: https://www.samsung.com/us/support/answer/ANS10002534/
[samsung-ru]: https://www.samsung.com/ru/support/galaxy-battery/optimization/
[samsung-versions]: https://www.samsung.com/ru/support/mobile-devices/apps-stop-working-in-background-mode/
[xiaomi-en]: https://www.mi.com/global/support/faq/details/KA-579104/
[xiaomi-ru]: https://www.mi.com/kz-ru/support/faq/details/KA-59735/
[oppo]: https://support.oppo.com/en/answer/?aid=2167255
[realme]: https://www.realme.com/in/support/kw/doc/2068398?articleIndex=7&queryId=be63975ff1ff411c975c3b3c0e204299
[huawei-en]: https://consumer.huawei.com/au/support/content/en-gb00428704/
[huawei-ru]: https://consumer.huawei.com/ru/support/content/ru-ru00428704/
[vivo-en]: https://asia-exstatic-vivofs.vivo.com/PSee2l50xoirPK7y/1727431071157/fb56ca15e5ae5423a2189aeb59ec6359.pdf#page=83
[vivo-ru]: https://ru-exstatic-vivofs.vivo.com/PSee2l50xoirPK7y/1727592791285/924907dc7f4b516682ae36eaa3e7f18f.pdf#page=88
[vivo-control]: https://asia-exstatic-vivofs.vivo.com/PSee2l50xoirPK7y/1709715366998/f9532f1c8e2f58c1c7f9b8a7cfeba7bc.pdf#page=24
[pixel-en]: https://support.google.com/pixelphone/answer/7015477?hl=en
[pixel-ru]: https://support.google.com/pixelphone/answer/7015477?hl=ru
