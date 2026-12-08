# Verslag opdracht 071

## 1. Bureaubladmeldingen-schakelaars

Uitzetten bewaart de uitstand direct zonder toestemming. Inschakelen roept de browsertoestemming direct vanuit de klik-handler aan en bewaart de voorkeur pas na toestemming.

Controle: `NotificationDropdown.test.tsx` — 2 tests geslaagd.

## 2. Cast en regie

Niet reproduceerbaar met de huidige bronnen: het genoemde eigenaarsscreenshot is niet aanwezig in de workspace. CastEnMeer.tsx gebruikt de gedeelde ComponentCard; de cast-rij scrolt horizontaal en wordt alleen in de smalle posterkolom gewrapt. Zonder screenshot of reproduceerbare viewport-maten is er geen aantoonbare fout om veilig te corrigeren. Open gelaten; verdergegaan naar punt 3.

## 3. Paneelvolgorde

ComponentCard-panelen zijn nu binnen hun bestaande paneelcontainer versleepbaar via de titelbalk. De volgorde wordt per route en container in lokale opslag bewaard; de detailpagina houdt zijn bestaande multi-kolomsortering. Test: paneelVolgorde.test.ts (herstelvolgorde); npx tsc -b, 3 gerichte tests en ESLint zonder fouten geslaagd.
