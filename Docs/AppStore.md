# App Store metadata (Sokak Okey, Unity build)

Prepared 2026-12-09 for the App Store listing of `com.shivassai.sokakokey`. The store copy is Turkish (the game's language); notes are English. Entering it in App Store Connect and submitting for review is account-bound: the user does it (App Store Connect → Sokak Okey → the version → App Information / Pricing / App Privacy).

Character limits are Apple's: name 30, subtitle 30, promotional text 170, keywords 100, description 4000.

## Name and subtitle
- **Name:** Sokak Okey
- **Subtitle:** Üsküdar'da 101 Okey ve Tavla

## Promotional text
Yaz akşamı, Üsküdar sahili, demli çay. Arkadaşlarını masana çağır, 101 Okey'e otur; boş sandalyeye bot geçer. Sadece oyun parası, gerçek para yok.

## Description
Üsküdar'da bir yaz akşamı. Deniz kenarındaki kıraathaneye giriyorsun, çaycı Rıza çayını getiriyor, dört arkadaş 101 Okey'e oturuyor.

KIRAATHANE
• 101 Okey ya da normal okey: tek başına ya da eşli, bot ya da arkadaşlarınla
• Taş çalma, seyirci olma, el sonu özeti
• Tavla masaları
• Çaycıdan kendine, masaya ya da herkese çay, oralet, Türk kahvesi ısmarla

SAHİL
• Simitçi, martılar, olta atıp istavrit, lüfer, palamut tutmak (bazen de eski bir ayakkabı)
• Banklarda ve sahil duvarında oturup Kız Kulesi'ne karşı çay
• İskeleden vapura bin, karşıya gidip dön

ARKADAŞLARLA
• Hazır sohbet cümleleri ve el sallama, gülme, dans gibi hareketler
• Seviyeler ve günlük görevler

GÜVENLİ VE ÜCRETSİZ
• Hesap yok, kişisel bilgi yok: sadece bir takma ad
• Serbest yazışma yok, sadece hazır cümleler
• Oyun parası gerçek parayla alınmaz ve satılmaz; uygulama içi satın alma yok

Not: Oyunda isteğe bağlı, sanal, kozmetik bir sigara eşyası vardır ve kullanıldığında sağlık uyarısı gösterilir.

## Keywords
okey,101,101 okey,tavla,kahvehane,kıraathane,çay,üsküdar,istanbul,taş,masa,arkadaş,türk

## Category
- Primary: Games → Board
- Secondary: Games → Card

## Age rating questionnaire (expected result: 18+)
- Simulated Gambling: **Frequent/Intense** (101 Okey and tavla for play money; it cannot be bought or cashed out). This answer alone gives the highest rating, which the user accepted on 2026-12-08.
- Tobacco, alcohol or drug use or references: **Infrequent/Mild**: the optional virtual cigarette, with a health warning.
- Contests: None (tournaments are web-only for now; change to Infrequent/Mild when they reach the app).
- Unrestricted web access: No. User-generated content / free-form chat: No (preset phrases and emotes only; nicknames are filtered).
- Violence, sexual content, horror, profanity: None.
- In-app purchases: None. Ads: None.

## App Privacy (nutrition labels)
- **Data used to track you:** none.
- **Data linked to you:** none (no account).
- **Data not linked to you:** *Identifiers → Device ID*: an anonymous random token made on the device. It keys the play-money wallet, levels and missions. Its use is "App Functionality".
- A nickname is shown to other players in the room. It is not tied to an identity. Answer "Other User Content → not collected": the nickname is shown in the session and not stored with any person.
- Voice chat is not in the Unity build, so there is no audio data.

## Review notes (App Review Information → Notes)
Sokak Okey is a multiplayer 101 Okey and tavla game set in a seaside kahvehane in Üsküdar. Open the app, type any nickname and tap the button to enter: no account or login is needed, and bots fill empty seats, so the reviewer can play alone. Walk to a table with the joystick and tap "Otur" to play. The money in the game is play money only: there are no in-app purchases, and it cannot be bought, sold or cashed out. Chat is limited to preset phrases. The optional virtual cigarette is cosmetic and shows a health warning.

## Screenshots needed (6.9" and 6.5" iPhone, landscape)
1. The kıraathane hall at sunset, players at okey tables.
2. The okey board during a 101 hand.
3. The sahil: someone fishing, gulls, Kız Kulesi.
4. The vapur at the iskele or crossing.
5. The çaycı menu / tea served.
6. Profile with level and daily missions.

Take them from a TestFlight build on a real iPhone (Side button + Volume up). The batchmode editor shots in `apps/unity/Logs/shots` are not store quality (no UI, editor lighting).
