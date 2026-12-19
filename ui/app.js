// EVA Control UI. In the app, state comes from the host (WebView2) and changes are sent back;
// opened in a normal browser it runs as a demo with sample data.
"use strict";

const T = {
  tr: {
    nav_headset: "Kulaklık", nav_home: "Durum", nav_sound: "Ses", nav_eq: "Ekolayzır", nav_mic: "Mikrofon",
    nav_control: "Kontrol", nav_buttons: "Tuşlar", nav_app: "Uygulama", nav_settings: "Ayarlar",
    foot_note: "Kulaklığa hiçbir komut gönderilmez. Tüm ayarlar Windows tarafında.",
    t_home: "Durum", s_home: "Kulaklığın şu anki bağlantısı, pili ve mikrofonu.",
    t_eq: "Ekolayzır", s_eq: "Noktaları sürükleyerek sesi şekillendir. Değişiklik anında duyulur ve kaydedilir.",
    t_mic: "Mikrofon", s_mic: "Discord, oyunlar ve tüm uygulamalar bu ayarlarla duyar.",
    t_buttons: "Tuşlar", s_buttons: "Kulaklığın tuşlarını kapat ya da onlara yeni görevler ver.",
    t_settings: "Ayarlar", s_settings: "Program nasıl davransın.",
    m_dongle: "2.4G kablosuz", m_bt: "Bluetooth", m_wired: "USB-C kablolu", m_none: "Bağlı değil",
    d_dongle: "Ses ve mikrofon dongle üzerinden", d_bt: "Ses ve mikrofon Bluetooth üzerinden",
    d_wired: "Kabloyla bağlı, şarj oluyor", d_none: "Kulaklığı aç ya da dongle'ı tak",
    bat_live: "Bluetooth'tan okundu, az önce", bat_last: "Son bilinen değer, {0} önce", bat_unknown: "Pil Bluetooth'ta okunabiliyor",
    bat_low: "Pil azaldı, şarj etmeyi düşün",
    mic_card: "Mikrofon", eq_card: "Ses profili",
    hs_off: "Kulaklıktan kapatıldı", hs_off_sub: "Açmak için kulaklığın orta tuşuna hızlıca 2 kez bas",
    mic_on: "Mikrofon açık", mic_off: "Mikrofon kapalı", mic_on_sub: "Kapatmak için tıkla", mic_off_sub: "Kimse seni duymuyor. Açmak için tıkla",
    mute_everywhere: "Tüm uygulamalarda, Discord dahil",
    eq_on: "Ekolayzır açık", new: "Yeni", copy: "Kopyala", more: "Diğer…",
    curve_hint: "Bir noktayı yukarı/aşağı sürükle ya da seçip ok tuşlarını kullan. Çift tıklamak o bandı sıfırlar.",
    quick: "Hızlı ayarlar", reset: "Varsayılana döndür",
    bass: "Bas", mid: "Orta", treble: "Tiz", balance: "Sol / sağ denge", level: "Ses seviyesi",
    bass_d: "Derinlik ve vuruş", mid_d: "Vokal ve diyalog", treble_d: "Detay ve ayak sesleri", balance_d: "Bir kulağı kıs", level_d: "Profilin genel seviyesi",
    protect: "Bozulmayı önle: güçlendirirken seviyeyi otomatik biraz kıs",
    test_title: "Kendini dinle", test_desc: "5 saniye konuş; kayıt ayarlarınla birlikte sana geri çalınır.",
    test_btn: "Kaydet ve dinle", rec: "Kaydediliyor… {0}", play: "Çalınıyor… {0}",
    voice: "Ses ayarları",
    boost: "Ses yükseltme", boost_d: "Sesin kısıksa artır", hum: "Uğultu kesme", hum_d: "Fan ve masa titreşimini temizler",
    body: "Kalınlık", body_d: "Sesin gövdesi", clarity: "Netlik", clarity_d: "Boğukluğu alır, sesi açar ve havadar yapar", bright: "Parlaklık", bright_d: "Tiz detay",
    noise: "Arka plan sesi azaltma", noise_d: "Konuşmadığında fan ve klavye sesini kısar",
    lv_1: "Hafif", lv_2: "Orta", lv_3: "Güçlü",
    p_off: "Orijinal", p_studio: "Stüdyo (temiz)", p_louder: "Daha yüksek", p_clear: "Oyun / Discord", p_warm: "Dolgun", p_fan: "Fan / uğultu",
    buttons_soon: "Tuş özelleştirme yakında", buttons_desc: "Oynat/duraklat, ileri/geri ve ses tuşlarına mikrofon kapatma, Discord kısayolu ya da istediğin bir işlemi atayabileceksin.",
    set_auto: "Ses cihazını otomatik değiştir", set_auto_d: "Dongle, kablo ya da Bluetooth'a geçtiğinde Windows sesi doğru EVA cihazına yönlendirilir.",
    set_warn: "Düşük pil uyarıları", set_warn_d: "Pil %20 ve %10'a düştüğünde bildirim gösterir.",
    set_start: "Windows ile başlat", set_start_d: "Bilgisayar açılınca saatin yanında hazır bekler.",
    off: "Kapalı", center: "Ortada", left: "Sol", right: "Sağ", min: "{0} dk", hour: "{0} sa",
    out_card: "Ses çıkışı", out_desc: "Windows sesi ve mikrofonu bu EVA cihazını kullanıyor.", make_default: "EVA'yı varsayılan yap",
    o_dongle: "EVA (dongle)", o_bt: "EVA (Bluetooth)", o_wired: "EVA (kablo)", o_none: "EVA bağlı değil",
    reset_profile: "Profili varsayılana döndür", profiles: "Profiller", rename: "Adlandır", delete: "Sil", import: "İçe aktar", export: "Dışa aktar",
    builtin: "hazır", confirm_profile: "\"{0}\" varsayılan ayarlarına döndürülsün mü?", confirm_mic: "Mikrofon ayarları varsayılana (işlemsiz) döndürülsün mü?",
    set_reset: "Tüm ayarları sıfırla", set_reset_d: "Ekolayzır profilleri, mikrofon ve program ayarları ilk kurulumdaki hâline döner. Kendi oluşturduğun profiller silinir.",
    set_reset_btn: "Sıfırla", confirm_all: "Tüm ayarlar sıfırlansın mı? Kendi profillerin silinecek.",
    track_hint: "Modu değiştirmek için kulaklıkta sağ tuşa 2 saniye bas.",
    bat_left: "Tahminen {0} kaldı", bat_charging: "Şarj oluyor",
    smart: "Akıllı özellikler", tag_on: "Açık", tag_off: "Kapalı", tag_soon: "Yakında",
    f_noise: "Arka plan sesi azaltma", f_noise_d: "Konuşmadığında fan ve klavye sesini kısar",
    f_game: "Oyuna göre profil", f_game_d: "Oyun açılınca EQ kendiliğinden değişir",
    f_limit: "Ses sınırı", f_limit_d: "İşitmeni korumak için azami seviye",
    f_surround: "Sanal 7.1 surround", f_surround_d: "Ayak seslerinin yönünü duy",
    f_mix: "Oyun / sohbet dengesi", f_mix_d: "Oyun ve Discord sesini ayrı ayarla",
    f_warn: "Düşük pil uyarısı", f_warn_d: "%20 ve %10'da bildirim",
    ok: "Tamam", cancel: "Vazgeç", save: "Kaydet",
    new_title: "Yeni profil", new_name: "Yeni profil", copy_title: "Profili kopyala", copy_suffix: " (kopya)", rename_title: "Profili yeniden adlandır",
    name_label: "Profil adı", delete_title: "Profili sil", confirm_delete: "\"{0}\" profili silinsin mi? Bu geri alınamaz.",
    builtin_locked: "Hazır profiller silinemez, ama ayarlarını değiştirip varsayılana döndürebilirsin.",
    reset_title: "Varsayılana döndür", reset_all_title: "Tüm ayarları sıfırla",
    set_discord: "Sessize alınca Discord'da da sessiz simgesini göster", set_discord_d: "EVA Kontrol'de mikrofonu kapattığında Discord'un kendi sessiz düğmesi de açılır. Bir kez kurulum gerekir.",
    discord_teach: "Discord'a öğret", discord_title: "Discord'a sessiz tuşunu öğret",
    discord_steps: "1. Discord'da Kullanıcı Ayarları → Tuş Atamaları → Tuş Ataması Ekle.\n2. Eylem olarak \"Sesi Kapat/Aç\" seç.\n3. \"Tuş atamasını kaydet\" düğmesine bas.\n4. Sonra buradaki Başlat'a bas: 3 saniye içinde EVA Kontrol özel bir tuş (F13) gönderir, Discord onu kaydeder.\n5. Discord'da \"Kaydı durdur\" de.\n\nDiscord'da elle sessize alırsan ikisi ters düşebilir; Discord'da bir kez tıklaman düzeltir.",
    discord_start: "Başlat", discord_wait: "Discord'a geç: 3 saniye içinde tuş gönderiliyor…", discord_done: "Tuş gönderildi. Discord'daki kutuda \"F13\" görünüyorsa kurulum tamam.",
    engine_row: "Ses modülü", engine_ok: "Kurulu ve çalışıyor: ekolayzır ve mikrofon ayarları Discord dahil her uygulamada geçerli.",
    engine_missing: "Kurulu değil: ayarlar kaydediliyor ama sese uygulanmıyor. Kur'a bas (Windows yönetici izni ister).",
    engine_partial: "Kurulu, ama şu an bağlı EVA cihazında henüz etkin değil (ör. kabloyla ilk bağlantı). Onar'a bas.",
    engine_install: "Kur", engine_repair: "Onar", tag_partial: "Eksik",
    tag_ok: "Kurulu", tag_missing: "Yok",
    st_btn: "Test sesini etrafımda dolaştır", st_hint: "Kısa bir ses başının etrafında 7 noktada döner. Açıkken arkadan geldiğini duyarsın; Kapalı'da hepsi sol-sağa toplanır.",
    sp_fl: "Ön sol", sp_fc: "Ön", sp_fr: "Ön sağ", sp_sr: "Sağ", sp_br: "Arka sağ", sp_bl: "Arka sol", sp_sl: "Sol", lic: "lisans gerekli",
    bt_live: "Canlı tuş testi", bt_live_d: "Kulaklıkta bir tuşa bas: bilgisayara ulaşan her basış burada yanar. Burada yanmayan bir hareket kulaklığın kendi işidir.",
    bt_map: "Tuş atamaları", bt_single: "Tek basış", bt_double: "Çift basış",
    bt_how: "Değiştirdiğin tuşlarda EVA Kontrol, tuşun normal işini yalnızca kulaklıktan geldiğinde durdurur ve seçtiğin işi yapar; klavyendeki medya tuşları etkilenmez. Çift / üç kez basış atarsan tek basış 0,35 sn sonra çalışır (sonraki basış bekleniyor). Basılı tutma yalnızca Yukarı / Aşağı'da algılanır (kulaklık basılı tutarken saniyede ~7 basış gönderir). Orta tuşta çift / üç kez basışı yavaş yap (aralarda yarım saniye); hızlı basışlar kulaklığın kendi işlevleridir. Bluetooth modunda tuşlar Windows'a başka yoldan gelir, orada değiştirilemez.",
    k_play: "Orta tuş", k_volup: "Yukarı", k_voldown: "Aşağı", k_prev: "Sol", k_next: "Sağ",
    kd_play: "Normalde: oynat / duraklat", kd_volup: "Normalde: ses +, basılı tutunca sürekli", kd_voldown: "Normalde: ses −, basılı tutunca sürekli", kd_prev: "Normalde: önceki parça", kd_next: "Normalde: sonraki parça",
    kf_play: "Kulaklığın kendisi: hızlı 2× mikrofon, 3× sesli asistan, 5× Bluetooth bağlantısını kes, 2 sn dil, 5 sn güç",
    kslow_play: "Buradaki çift / üç kez basış YAVAŞ yapılır: bas, yarım saniye bekle, bas. Hızlı basışları kulaklık kendine ayırıyor. Atarsan tek basış ~1 sn gecikir.",
    kf_prev: "Kulaklığın kendisi: 2 sn basılı tut → oyun / müzik modu", kf_next: "Kulaklığın kendisi: 2 sn basılı tut → 2.4G / Bluetooth",
    bt_triple: "Üç kez basış", bt_hold: "Basılı tutma", hold_na: "Kulaklık bildirmiyor", holding: "basılı tutuluyor",
    hold_na_d: "Bu tuşu basılı tuttuğunda kulaklık bilgisayara sadece tek basış gönderiyor (basılı tutmayı kendi 2 / 5 sn işlevleri için kullanıyor).", a_holddefault: "Normal (ses sürekli değişir)", held: "{0} sn basılı",
    a_default: "Normal işi (değiştirme)", a_none: "Hiçbir şey (kapalı)", a_nodouble: "Yok", a_playpause: "Oynat / duraklat", a_next: "Sonraki parça", a_prev: "Önceki parça",
    a_volup: "Ses +", a_voldown: "Ses −", a_micmute: "Mikrofonu kapat / aç (Discord dahil)", a_spkmute: "Kulaklık sesini kapat / aç",
    a_eqtoggle: "Ekolayzırı aç / kapat", a_eqnext: "Sonraki ses profili", a_open: "EVA Kontrol'ü aç",
    bt_fixed: "Kulaklığın kendi işlevleri", bt_fixed_d: "Bunlar kulaklığın içinde olur ve bilgisayara hiç sinyal göndermez. Değiştirmek için kulaklığa komut göndermek gerekir; kulaklığına zarar verme riski olduğu için bunu yapmıyoruz.",
    fx_1: "Orta tuş: hızlı 2× mikrofon, 3× sesli asistan, 5× Bluetooth bağlantısını kes, 2 sn dil (EN/TR), 5 sn aç / kapat",
    fx_2: "Sol 2 sn basılı: oyun / müzik modu",
    fx_3: "Sağ 2 sn basılı: 2.4G / Bluetooth",
    bt_tip: "İpucu: Mikrofonu her yerde (Discord dahil) kapatmak için örneğin Aşağı'ya çift basışa \"Mikrofonu kapat / aç\" ata. Kulaklığın kendi kapatması Discord'da görünmez, bu görünür.",
    lim_1: "Hafif", lim_2: "Orta", lim_3: "Güçlü",
    f_limit_d: "Ani patlama ve bağırma gibi yüksek sesleri bu seviyede tutar; sessiz sesler değişmez. Kulağını korur.",
    f_mix_d: "Ortada ikisi de tam ses. Sola çekersen Discord kısılır, sağa çekersen oyun ve diğer sesler kısılır.",
    mix_game: "Oyun", mix_chat: "Sohbet", mix_center: "Eşit", mix_more_game: "Oyun öne", mix_more_chat: "Sohbet öne",
    game_desc_empty: "Bir oyun ekle; o oyun açılınca seçtiğin ses profili kendiliğinden kullanılır, kapanınca seninki geri gelir.",
    game_desc: "Listedeki oyun açılınca profili kendiliğinden değişir, kapanınca seninki geri gelir.",
    game_add: "Oyun ekle", game_running: "şu an açık", game_remove: "Kaldır", game_active: "{0} açık",
    gd_desc: "Oyun açıksa listeden seç; değilse oyunun .exe dosyasını bul.", gd_browse: "Bilgisayarda bul (.exe)…",
    gd_profile: "Bu oyunda kullanılacak ses profili", gd_ok: "Ekle", gd_none: "Pencereli açık program yok.",
    f_surround_d: "Oyunlar 7.1 sesi Windows'a verir; Windows Sonic ya da Dolby Atmos bunu kulaklık için 3B sese çevirir: ayak seslerinin önden mi arkadan mı geldiğini duyarsın. Oyunun ses ayarından 7.1 / surround seçmeyi unutma. Müzik ve Discord etkilenmez.",
    sonic_switch: "Windows Sonic for Headphones (sanal 7.1)", sonic_open: "Windows ses ayarlarını aç",
    spatial_note_on: "Açık: oyunun ses ayarından 7.1 / surround seç. Kapalı'ya basarak normal stereoya dönersin.",
    spatial_note_off: "Kapalı: normal stereo ses. Birini seçince sanal 7.1 açılır.",
    sonic_unsupported: "Bu bağlantıda Windows uzamsal sesi desteklemiyor.", sonic_unknown: "Durum okunuyor…",
    ai_short: "Yapay zekâ gürültü engelleme", ai_title: "Yapay zekâ gürültü engelleme",
    ai_desc: "Konuşurken bile fan, klavye ve oda sesini temizler (RNNoise). Mikrofona 10 ms gecikme ekler; kulaklık sesi etkilenmez.",
  },
  en: {
    nav_headset: "Headset", nav_home: "Status", nav_sound: "Sound", nav_eq: "Equalizer", nav_mic: "Microphone",
    nav_control: "Control", nav_buttons: "Buttons", nav_app: "App", nav_settings: "Settings",
    foot_note: "No commands are ever sent to the headset. Everything happens in Windows.",
    t_home: "Status", s_home: "The headset's current connection, battery and microphone.",
    t_eq: "Equalizer", s_eq: "Drag the points to shape the sound. Changes are heard and saved instantly.",
    t_mic: "Microphone", s_mic: "Discord, games and every app hear you with these settings.",
    t_buttons: "Buttons", s_buttons: "Turn the headset's buttons off or give them new jobs.",
    t_settings: "Settings", s_settings: "How the app behaves.",
    m_dongle: "2.4G wireless", m_bt: "Bluetooth", m_wired: "USB-C wired", m_none: "Not connected",
    d_dongle: "Sound and mic through the dongle", d_bt: "Sound and mic over Bluetooth",
    d_wired: "Connected by cable, charging", d_none: "Turn the headset on or plug in the dongle",
    bat_live: "Read over Bluetooth just now", bat_last: "Last known value, {0} ago", bat_unknown: "Battery can be read over Bluetooth",
    bat_low: "Battery is low, consider charging",
    mic_card: "Microphone", eq_card: "Sound profile",
    hs_off: "Muted on the headset", hs_off_sub: "Press the headset's center button twice quickly to unmute",
    mic_on: "Microphone on", mic_off: "Microphone off", mic_on_sub: "Click to mute", mic_off_sub: "Nobody can hear you. Click to unmute",
    mute_everywhere: "In every app, Discord included",
    eq_on: "Equalizer on", new: "New", copy: "Copy", more: "More…",
    curve_hint: "Drag a point up or down, or select it and use the arrow keys. Double-click resets that band.",
    quick: "Quick controls", reset: "Restore default",
    bass: "Bass", mid: "Mid", treble: "Treble", balance: "Left / right balance", level: "Level",
    bass_d: "Depth and punch", mid_d: "Vocals and dialogue", treble_d: "Detail and footsteps", balance_d: "Turn one ear down", level_d: "Overall level of the profile",
    protect: "Prevent distortion: lower the level a little when boosting",
    test_title: "Hear yourself", test_desc: "Talk for 5 seconds; the recording plays back with your settings.",
    test_btn: "Record and listen", rec: "Recording… {0}", play: "Playing… {0}",
    voice: "Voice settings",
    boost: "Volume boost", boost_d: "Raise it if you sound quiet", hum: "Hum cut", hum_d: "Removes fan and desk rumble",
    body: "Body", body_d: "Warmth of your voice", clarity: "Clarity", clarity_d: "Removes boxiness, opens the voice up and adds air", bright: "Brightness", bright_d: "High detail",
    noise: "Background noise reduction", noise_d: "Turns fan and keyboard noise down while you're not talking",
    lv_1: "Light", lv_2: "Medium", lv_3: "Strong",
    p_off: "Original", p_studio: "Studio (clean)", p_louder: "Louder", p_clear: "Game / Discord", p_warm: "Full", p_fan: "Fan / hum",
    buttons_soon: "Button customization is coming", buttons_desc: "You'll be able to give play/pause, next/previous and the volume buttons new jobs, like muting the mic or a Discord shortcut.",
    set_auto: "Switch sound device automatically", set_auto_d: "When you move to the dongle, cable or Bluetooth, Windows sound follows to the right EVA device.",
    set_warn: "Low battery warnings", set_warn_d: "Shows a notification at 20% and 10%.",
    set_start: "Start with Windows", set_start_d: "Waits next to the clock when the computer starts.",
    off: "Off", center: "Center", left: "Left", right: "Right", min: "{0} min", hour: "{0} h",
    out_card: "Sound output", out_desc: "Windows sound and the microphone use this EVA device.", make_default: "Make EVA the default",
    o_dongle: "EVA (dongle)", o_bt: "EVA (Bluetooth)", o_wired: "EVA (cable)", o_none: "EVA not connected",
    reset_profile: "Restore profile default", profiles: "Profiles", rename: "Rename", delete: "Delete", import: "Import", export: "Export",
    builtin: "built-in", confirm_profile: "Restore \"{0}\" to its default settings?", confirm_mic: "Restore microphone settings to default (no processing)?",
    set_reset: "Reset all settings", set_reset_d: "Equalizer profiles, microphone and app settings go back to how they were after installing. Profiles you created are deleted.",
    set_reset_btn: "Reset", confirm_all: "Reset all settings? Your own profiles will be deleted.",
    track_hint: "To change mode, hold the right button on the headset for 2 seconds.",
    bat_left: "About {0} left", bat_charging: "Charging",
    smart: "Smart features", tag_on: "On", tag_off: "Off", tag_soon: "Coming soon",
    f_noise: "Background noise reduction", f_noise_d: "Turns fan and keyboard noise down while you're not talking",
    f_game: "Per-game profiles", f_game_d: "The EQ switches when a game starts",
    f_limit: "Volume limit", f_limit_d: "A maximum level to protect your hearing",
    f_surround: "Virtual 7.1 surround", f_surround_d: "Hear which way footsteps come from",
    f_mix: "Game / chat balance", f_mix_d: "Set game and Discord volume separately",
    f_warn: "Low battery warning", f_warn_d: "Notifies at 20% and 10%",
    ok: "OK", cancel: "Cancel", save: "Save",
    new_title: "New profile", new_name: "New profile", copy_title: "Copy profile", copy_suffix: " (copy)", rename_title: "Rename profile",
    name_label: "Profile name", delete_title: "Delete profile", confirm_delete: "Delete the \"{0}\" profile? This can't be undone.",
    builtin_locked: "Built-in profiles can't be deleted, but you can change them and restore their defaults.",
    reset_title: "Restore default", reset_all_title: "Reset all settings",
    set_discord: "Also show Discord's mute icon when I mute", set_discord_d: "When you mute in EVA Control, Discord's own mute button turns on too. Needs a one-time setup.",
    discord_teach: "Teach Discord", discord_title: "Teach Discord the mute key",
    discord_steps: "1. In Discord: User Settings → Keybinds → Add a Keybind.\n2. Choose the action \"Toggle Mute\".\n3. Click \"Record Keybind\".\n4. Then press Start here: within 3 seconds EVA Control sends a special key (F13) and Discord records it.\n5. Click \"Stop Recording\" in Discord.\n\nIf you mute by hand inside Discord the two can get out of step; one click in Discord fixes it.",
    discord_start: "Start", discord_wait: "Switch to Discord: sending the key in 3 seconds…", discord_done: "Key sent. If Discord's box shows \"F13\", setup is done.",
    engine_row: "Sound module", engine_ok: "Installed and running: EQ and microphone settings apply in every app, Discord included.",
    engine_missing: "Not installed: settings are saved but not applied to the sound. Press Install (Windows asks for administrator permission).",
    engine_partial: "Installed, but not active on the EVA device connected now yet (e.g. first time on the cable). Press Repair.",
    engine_install: "Install", engine_repair: "Repair", tag_partial: "Incomplete",
    tag_ok: "Installed", tag_missing: "Missing",
    st_btn: "Walk a test sound around me", st_hint: "A short sound circles your head at 7 points. With surround on you hear it behind you; with Off it all collapses to left / right.",
    sp_fl: "Front left", sp_fc: "Front", sp_fr: "Front right", sp_sr: "Right", sp_br: "Back right", sp_bl: "Back left", sp_sl: "Left", lic: "licence needed",
    bt_live: "Live button test", bt_live_d: "Press a button on the headset: every press that reaches the PC lights up here. A gesture that doesn't light up is handled inside the headset.",
    bt_map: "Button assignments", bt_single: "Single press", bt_double: "Double press",
    bt_how: "For buttons you change, EVA Control stops the button's normal job only when it comes from the headset and does your choice instead; your keyboard's media keys are not affected. With a double / triple press assigned, the single press runs 0.35 s later (it waits for another press). Hold is only detectable on Up / Down (while held the headset sends ~7 presses a second). On the center button press double / triple slowly (half a second between presses); fast presses are the headset's own functions. In Bluetooth mode the buttons reach Windows another way and can't be changed.",
    k_play: "Center button", k_volup: "Up", k_voldown: "Down", k_prev: "Left", k_next: "Right",
    kd_play: "Normally: play / pause", kd_volup: "Normally: volume +, continuous when held", kd_voldown: "Normally: volume −, continuous when held", kd_prev: "Normally: previous track", kd_next: "Normally: next track",
    kf_play: "Headset's own: fast 2× mic, 3× voice assistant, 5× drop Bluetooth, 2 s language, 5 s power",
    kslow_play: "Double / triple press here are SLOW: press, wait half a second, press. The headset keeps fast presses for itself. If you assign them, the single press waits ~1 s.",
    kf_prev: "Headset's own: hold 2 s → game / music mode", kf_next: "Headset's own: hold 2 s → 2.4G / Bluetooth",
    bt_triple: "Triple press", bt_hold: "Hold", hold_na: "Not reported", holding: "held",
    hold_na_d: "When you hold this button the headset sends the PC only a single press (it keeps holds for its own 2 / 5 s functions).", a_holddefault: "Normal (volume keeps changing)", held: "held {0} s",
    a_default: "Its normal job (unchanged)", a_none: "Nothing (off)", a_nodouble: "None", a_playpause: "Play / pause", a_next: "Next track", a_prev: "Previous track",
    a_volup: "Volume +", a_voldown: "Volume −", a_micmute: "Mute / unmute mic (Discord too)", a_spkmute: "Mute / unmute headphones",
    a_eqtoggle: "Equalizer on / off", a_eqnext: "Next sound profile", a_open: "Open EVA Control",
    bt_fixed: "The headset's own functions", bt_fixed_d: "These happen inside the headset and send no signal to the PC. Changing them would mean sending commands to the headset; we don't, because that could harm it.",
    fx_1: "Center: fast 2× mic, 3× voice assistant, 5× drop Bluetooth, 2 s language (EN/TR), 5 s power on / off",
    fx_2: "Left held 2 s: game / music mode",
    fx_3: "Right held 2 s: 2.4G / Bluetooth",
    bt_tip: "Tip: to mute the mic everywhere (Discord too), assign \"Mute / unmute mic\" to, say, a double press of Down. The headset's own mute doesn't show in Discord; this one does.",
    lim_1: "Light", lim_2: "Medium", lim_3: "Strong",
    f_limit_d: "Keeps loud sounds like explosions and shouting at this level; quiet sounds stay the same. Protects your hearing.",
    f_mix_d: "In the middle both are at full volume. Slide left to turn Discord down, right to turn the game and other sounds down.",
    mix_game: "Game", mix_chat: "Chat", mix_center: "Equal", mix_more_game: "More game", mix_more_chat: "More chat",
    game_desc_empty: "Add a game: while it runs, the sound profile you pick is used automatically, and yours comes back when it closes.",
    game_desc: "When a listed game starts its profile is used automatically; yours comes back when it closes.",
    game_add: "Add game", game_running: "running now", game_remove: "Remove", game_active: "{0} running",
    gd_desc: "If the game is open, pick it from the list; otherwise find its .exe file.", gd_browse: "Find on this PC (.exe)…",
    gd_profile: "Sound profile for this game", gd_ok: "Add", gd_none: "No programs with a window are open.",
    f_surround_d: "Games send 7.1 sound to Windows; Windows Sonic or Dolby Atmos turns it into 3D sound for headphones, so you hear whether footsteps are in front or behind. Remember to pick 7.1 / surround in the game's audio settings. Music and Discord are not affected.",
    sonic_switch: "Windows Sonic for Headphones (virtual 7.1)", sonic_open: "Open Windows sound settings",
    spatial_note_on: "On: pick 7.1 / surround in the game's audio settings. Press Off to go back to normal stereo.",
    spatial_note_off: "Off: normal stereo sound. Pick one to turn virtual 7.1 on.",
    sonic_unsupported: "Windows doesn't support spatial sound on this connection.", sonic_unknown: "Reading the setting…",
    ai_short: "AI noise suppression", ai_title: "AI noise suppression",
    ai_desc: "Removes fan, keyboard and room noise even while you talk (RNNoise). Adds 10 ms to the microphone only; headphone sound is not affected.",
  }
};

const FREQS = [31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];

// ----- state (demo values; the app replaces them) -----
const S = {
  lang: "tr",
  mode: "dongle",
  battery: { value: 60, live: false, ageMin: 42, hoursLeft: 14,
             history: [100, 97, 94, 92, 88, 85, 83, 80, 77, 75, 73, 70, 68, 66, 64, 62, 60] },
  features: { noise: false, game: null, limit: null, surround: null, mix: null, warn: true },
  micMuted: false,
  eq: {
    on: true,
    active: "Oyun",
    profiles: [   // demo copy of the built-in presets (same values as the app); names follow the language
      { id: "game", name: "Oyun", bands: [2, 1.5, 0, -1.5, -0.5, 0, 1.5, 2.5, 1.5, 1], bass: 0, mid: 0, treble: 0, balance: 0, preamp: 0 },
      { id: "music", name: "Müzik", bands: [4, 4, 2.5, -0.5, -0.5, 0, 0.5, 1, 0.5, 1.5], bass: 0, mid: 0, treble: 0, balance: 0, preamp: 0 },
      { id: "music2", name: "Müzik (enerjik)", bands: [6, 5, 3, 0, -1.5, -1, 0, 2, 3, 3], bass: 0, mid: 0, treble: 0, balance: 0, preamp: 0 },
      { id: "fps", name: "FPS (ayak sesleri)", bands: [-4, -3.5, -2.5, -2, -0.5, 1, 3, 4.5, 2, 0], bass: 0, mid: 0, treble: 0, balance: 0, preamp: 0 },
      { id: "movie", name: "Film", bands: [4, 3, 1, -1, 0, 1, 2, 1.5, 1, 1], bass: 0, mid: 0, treble: 0, balance: 0, preamp: 0 },
      { id: "my", name: "Benim profilim", bands: [2, 2, 1, 0, 0, 1, 1, 2, 1, 0], bass: 0, mid: 0, treble: 0, balance: 0, preamp: 0, custom: true }
    ]
  },
  mic: { preset: "clear", boost: 8, hum: 120, body: -4, clarity: 5, bright: 2, noise: 1, ai: true },
  settings: { autoSwitch: true, lowWarn: true, startup: false, discord: false, engine: "ok", limit: 0, canFix: true },
  mix: 0,
  buttons: { single: ["default", "default", "default", "default", "default"], double: ["none", "micmute", "none", "none", "none"],
             triple: ["none", "none", "none", "none", "none"], hold: ["default", "default", "default", "default", "default"] },
  games: { rules: [{ exe: "valorant", profile: "FPS (ayak sesleri)" }], active: null, activeProfile: null },   // demo
  spatial: { known: true, supported: true, active: "{1459AC38-3875-49BF-BB59-0FE80F4D395D}", activeName: "Dolby Atmos for Headphones",
             formats: [{ id: "{B53D940C-B846-4831-9F76-D102B9B725A0}", name: "Windows Sonic" }, { id: "{1459AC38-3875-49BF-BB59-0FE80F4D395D}", name: "Dolby Atmos" }] },
  version: "1.0"
};

const DEMO_NAMES = { game: ["Oyun", "Game"], music: ["Müzik", "Music"], music2: ["Müzik (enerjik)", "Music (energetic)"],
  fps: ["FPS (ayak sesleri)", "FPS (footsteps)"], movie: ["Film", "Movie"], my: ["Benim profilim", "My profile"] };
function demoNames() {        // browser demo only: the app sends real (already translated) names
  for (const p of S.eq.profiles) {
    const n = DEMO_NAMES[p.id]; if (!n) continue;
    const name = n[S.lang === "en" ? 1 : 0];
    if (S.eq.active === p.name) S.eq.active = name;
    for (const r of S.games.rules) if (n.includes(r.profile)) r.profile = name;
    p.name = name;
  }
}
const DEFAULTS = JSON.parse(JSON.stringify(S.eq.profiles));
const isApp = !!(window.chrome && window.chrome.webview);
if (/[?&]shot/.test(location.search)) document.documentElement.classList.add("app");   // screenshots: no demo bar
if (isApp) document.documentElement.classList.add("app");
const send = (type, data) => { if (isApp) window.chrome.webview.postMessage({ type, ...data }); };

const $ = (s, r = document) => r.querySelector(s);
const $$ = (s, r = document) => [...r.querySelectorAll(s)];
const t = (k, ...a) => (T[S.lang][k] ?? k).replace(/\{(\d)\}/g, (_, i) => a[i]);
const prof = () => S.eq.profiles.find(p => p.name === S.eq.active) || S.eq.profiles[0];
const signed = (v, unit = " dB") => (v > 0 ? "+" : "") + v + unit;

// ----- dialog (replaces the browser's confirm/prompt, which look foreign in an app) -----
// ask({ title, text, input, ok, danger }) -> Promise: the typed text (input), true (confirm) or null (cancelled)
function ask({ title, text = "", input = null, ok = t("ok"), danger = false }) {
  const dlg = $("#dialog");
  $("#dlg-title").textContent = title;
  const p = $("#dlg-text"); p.textContent = text; p.hidden = !text;
  const field = $("#dlg-input"), lab = $("#dlg-label");
  lab.hidden = input === null;
  if (input !== null) { field.value = input; $("#dlg-label-text").textContent = t("name_label"); }
  const okBtn = $("#dlg-ok"); okBtn.textContent = ok; okBtn.classList.toggle("danger", danger);
  $("#dlg-cancel").textContent = t("cancel");
  dlg.showModal();
  if (input !== null) { field.focus(); field.select(); } else okBtn.focus();
  return new Promise(resolve => {
    let settled = false;
    const done = v => { if (settled) return; settled = true; dlg.onclose = null; if (dlg.open) dlg.close(); resolve(v); };
    okBtn.onclick = e => { e.preventDefault(); const v = input !== null ? field.value.trim() : true; if (input !== null && !v) { field.focus(); return; } done(v); };
    $("#dlg-cancel").onclick = e => { e.preventDefault(); done(null); };
    field.onkeydown = e => { if (e.key === "Enter") { e.preventDefault(); okBtn.click(); } };
    dlg.onclose = () => done(null);   // Esc
  });
}

let toastTimer = 0;
function toast(text, kind = "info") {
  const el = $("#toast");
  el.textContent = text; el.dataset.kind = kind; el.classList.add("show");
  clearTimeout(toastTimer); toastTimer = setTimeout(() => el.classList.remove("show"), kind === "error" ? 6000 : 4000);
}

// ----- navigation -----
let page = "home";
function go(p) {
  page = p;
  $$(".nav-item").forEach(b => b.classList.toggle("active", b.dataset.page === p));
  $$(".page").forEach(s => s.classList.toggle("active", s.id === "page-" + p));
  $("#page-title").textContent = t("t_" + p);
  $("#page-sub").textContent = t("s_" + p);
  if (p === "eq") drawCurve();
}
$$(".nav-item").forEach(b => b.addEventListener("click", () => go(b.dataset.page)));
{ const h = location.hash.slice(1); if (["home", "eq", "mic", "buttons", "settings"].includes(h)) page = h; }

// ----- i18n -----
function applyLang() {
  document.documentElement.lang = S.lang;
  $$("[data-i18n]").forEach(el => { el.textContent = t(el.dataset.i18n); });
  $$(".lang button").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.lang === S.lang)));
  if (!isApp) demoNames();
  $(".version").textContent = "v" + S.version;
  buildSliders(); buildMicPresets(); renderAll(); renderSettings(); go(page);
}
$$(".lang button").forEach(b => b.addEventListener("click", () => { S.lang = b.dataset.lang; send("lang", { lang: S.lang }); applyLang(); }));

// ----- status / home -----
function ago(min) { return min < 60 ? t("min", Math.max(1, min)) : t("hour", Math.floor(min / 60)); }

function renderStatus() {
  document.documentElement.dataset.mode = S.mode;
  $("#status-text").textContent = t("m_" + S.mode);
  $("#home-out").textContent = t("o_" + S.mode);
  $("#home-mode").textContent = t("m_" + S.mode);
  $("#home-device").textContent = t("d_" + S.mode);
  $$(".mode-track .seg").forEach(x => x.classList.toggle("on", x.dataset.m === S.mode));
  const off = !!(S.micMuted || S.headsetMuted);
  document.documentElement.classList.toggle("muted-mic", off);

  const b = S.battery, el = $("#battery");
  const known = b.value >= 0;
  $("#bat-num").textContent = known ? b.value : "–";
  $(".battery-num .pct").hidden = !known;
  $("#bat-left").textContent = S.mode === "wired" ? t("bat_charging") : known && b.hoursLeft ? t("bat_left", t("hour", b.hoursLeft)) : "";
  drawSpark(known ? (b.history || []) : []);
  el.classList.toggle("low", known && b.value <= 20);
  $("#status-bat").hidden = !known;
  $("#status-bat-text").textContent = known ? (S.lang === "tr" ? "%" + b.value : b.value + "%") : "";
  $("#status-bat .lvl").setAttribute("width", known ? Math.max(1, 12.5 * b.value / 100) : 0);
  $("#status").classList.toggle("low", known && b.value <= 20);
  el.classList.toggle("estimate", known && !b.live);
  $("#bat-note").textContent = !known ? t("bat_unknown") : b.value <= 20 ? t("bat_low") : b.live ? t("bat_live") : t("bat_last", ago(b.ageMin));

  for (const id of ["#home-mute", "#mic-mute"]) $(id).setAttribute("aria-pressed", String(off));
  $("#home-mute-title").textContent = $("#mic-mute-title").textContent = t(S.micMuted ? "mic_off" : S.headsetMuted ? "hs_off" : "mic_on");
  $("#home-mute-sub").textContent = t(S.micMuted ? "mic_off_sub" : S.headsetMuted ? "hs_off_sub" : "mic_on_sub");
}
for (const id of ["#home-mute", "#mic-mute"]) $(id).addEventListener("click", () => { S.micMuted = !S.micMuted; send("mute", { muted: S.micMuted }); renderStatus(); });

function drawSpark(h) {
  const svg = $("#bat-spark"); svg.innerHTML = "";
  if (h.length < 2) return;
  const W2 = 220, H2 = 44, x = i => i / (h.length - 1) * W2, y = v => H2 - 2 - v / 100 * (H2 - 4);
  const ln = h.map((v, i) => (i ? "L" : "M") + x(i).toFixed(1) + "," + y(v).toFixed(1)).join("");
  el("path", { d: ln + `L${W2},${H2}L0,${H2}Z`, class: "area" }, svg);
  el("path", { d: ln, class: "ln" }, svg);
}

// ----- smart features (home) -----
function tag(el, on, text) { el.textContent = text ?? t(on ? "tag_on" : "tag_off"); el.classList.toggle("on", !!on); }

function renderSmart() {
  // volume limit
  const seg = $("#limit-seg"); seg.innerHTML = "";
  [0, 1, 2, 3].forEach(i => {
    const b = document.createElement("button"); b.textContent = t(i ? "lim_" + i : "off");
    b.setAttribute("aria-pressed", String(S.settings.limit === i));
    b.addEventListener("click", () => { S.settings.limit = i; send("setting", { key: "limit", value: i }); renderSmart(); });
    seg.appendChild(b);
  });
  tag($("#limit-tag"), S.settings.limit > 0, S.settings.limit ? t("lim_" + S.settings.limit) : null);

  // game / chat balance
  const mx = $("#mix");
  if (document.activeElement !== mx) mx.value = S.mix;
  paintMix();

  // per-game profiles
  const g = S.games, list = $("#game-list"); list.innerHTML = "";
  for (const r of g.rules) {
    const row = document.createElement("div"); row.className = "game-row" + (g.active === r.exe ? " running" : "");
    row.innerHTML = `<span class="game-name"><i></i><span></span><small></small></span><span class="select-wrap"><select></select></span><button class="icon-btn" title=""><svg viewBox="0 0 20 20"><path d="M5 5l10 10M15 5L5 15"/></svg></button>`;
    row.querySelector(".game-name span").textContent = r.exe;
    row.querySelector("small").textContent = g.active === r.exe ? t("game_running") : "";
    const sel = row.querySelector("select");
    for (const p of S.eq.profiles) { const o = document.createElement("option"); o.value = o.textContent = p.name; o.selected = p.name === r.profile; sel.appendChild(o); }
    sel.addEventListener("change", () => { r.profile = sel.value; send("gameAdd", { exe: r.exe, profile: sel.value }); });
    const rm = row.querySelector(".icon-btn"); rm.title = rm.ariaLabel = t("game_remove");
    rm.addEventListener("click", () => { g.rules = g.rules.filter(x => x !== r); send("gameRemove", { exe: r.exe }); renderSmart(); });
    list.appendChild(row);
  }
  $("#game-desc").textContent = t(g.rules.length ? "game_desc" : "game_desc_empty");
  tag($("#game-tag"), !!g.active, g.active ? t("game_active", g.active) : (g.rules.length ? String(g.rules.length) : t("tag_off")));

  // virtual 7.1
  // virtual 7.1: Off + every headphone format Windows can use on this device
  const sp = S.spatial, seg2 = $("#spatial-seg"); seg2.innerHTML = "";
  const opts = [{ id: "", name: t("off") }, ...(sp.formats || [])];
  for (const f of opts) {
    const b = document.createElement("button"); b.textContent = f.name;
    if (f.license) { b.classList.add("locked"); b.title = t("lic"); const sm = document.createElement("small"); sm.textContent = " · " + t("lic"); b.appendChild(sm); }
    const on = (sp.active || "").toLowerCase() === f.id.toLowerCase();
    b.setAttribute("aria-pressed", String(on));
    b.disabled = !sp.known || !sp.supported;
    b.addEventListener("click", () => {
      if (on) return;
      send("spatial", { id: f.id });
      if (!isApp) { sp.active = f.id; sp.activeName = f.id ? f.name : null; renderSmart(); }
    });
    seg2.appendChild(b);
  }
  const activeName = sp.active ? (sp.activeName && sp.activeName !== "?" ? sp.activeName : "?") : null;
  tag($("#sonic-tag"), !!sp.active, activeName ? activeName.replace(" for Headphones", "") : null);
  $("#sonic-note").textContent = !sp.known ? t("sonic_unknown") : !sp.supported ? t("sonic_unsupported") : t(sp.active ? "spatial_note_on" : "spatial_note_off");

  // AI noise switches
  for (const b of $$("[data-ai]")) b.setAttribute("aria-pressed", String(!!S.mic.ai && S.mic.preset !== "off"));
}

function paintMix() {
  const mx = $("#mix"), v = +mx.value, p = (v + 100) / 2;
  mx.style.setProperty("--a", Math.min(p, 50) + "%"); mx.style.setProperty("--b", Math.max(p, 50) + "%");
  tag($("#mix-tag"), v !== 0, v === 0 ? t("mix_center") : t(v < 0 ? "mix_more_game" : "mix_more_chat"));
}
let mixTimer = 0;
$("#mix").addEventListener("input", e => {
  let v = +e.target.value; if (Math.abs(v) < 10) { v = 0; e.target.value = 0; }   // clicks into the middle
  S.mix = v; paintMix();
  clearTimeout(mixTimer); mixTimer = setTimeout(() => send("mix", { value: v }), 120);
});
$("#mix").addEventListener("dblclick", e => { e.target.value = 0; S.mix = 0; paintMix(); send("mix", { value: 0 }); });

$("#sonic-open").addEventListener("click", () => send("spatialOpen", {}));

for (const b of $$("[data-ai]")) b.addEventListener("click", () => {
  S.mic.ai = !(S.mic.ai && S.mic.preset !== "off");
  if (S.mic.preset === "off") S.mic.preset = "custom";
  else if (S.mic.preset !== "custom") S.mic.preset = "custom";
  send("mic", { mic: S.mic }); buildMicPresets(); renderSmart();
});

// ----- surround test -----
const RING = [["fl", -30], ["fc", 0], ["fr", 30], ["sr", 90], ["br", 150], ["bl", -150], ["sl", -90]];
function drawRing(active = -1) {
  const svg = $("#ring"); svg.innerHTML = "";
  el("circle", { cx: 60, cy: 60, r: 44, class: "orbit" }, svg);
  el("ellipse", { cx: 60, cy: 60, rx: 11, ry: 13, class: "head" }, svg);
  el("path", { d: "M56 47.5 60 43l4 4.5", class: "nose" }, svg);
  RING.forEach(([k, deg], i) => {
    const a = (deg - 90) * Math.PI / 180, x = 60 + 44 * Math.cos(a), y = 60 + 44 * Math.sin(a);
    const c = el("circle", { cx: x.toFixed(1), cy: y.toFixed(1), r: i === active ? 7 : 4.5, class: "spk" + (i === active ? " on" : "") }, svg);
    const tt = el("title", {}, c); tt.textContent = t("sp_" + k);
  });
}
$("#surround-test").addEventListener("click", () => {
  const b = $("#surround-test"); if (b.disabled) return;
  b.disabled = true; send("surroundTest", {});
  if (!isApp) { let i = 0; const tick = () => { onSurround(i < 7 ? i : -1); if (i++ < 7) setTimeout(tick, 850); }; tick(); }
});
function onSurround(pos) {
  drawRing(pos);
  const b = $("#surround-test"); b.disabled = pos >= 0; b.classList.toggle("playing", pos >= 0);
  b.querySelector("span").textContent = pos >= 0 ? t("sp_" + RING[pos][0]) : t("st_btn");
}

// ----- buttons page -----
const KEYS = ["volup", "voldown", "play", "next", "prev"];      // index order used by the app
const ROWS = ["play", "volup", "voldown", "prev", "next"];      // shown in the manual's order: center, up, down, left, right
const SLOTS = ["single", "double", "triple", "hold"];
const SINGLE = ["default", "none", "playpause", "next", "prev", "volup", "voldown", "micmute", "spkmute", "eqtoggle", "eqnext", "open"];
const DOUBLE = ["none", "playpause", "next", "prev", "volup", "voldown", "micmute", "spkmute", "eqtoggle", "eqnext", "open"];
const HOLD = ["default", "none", "playpause", "next", "prev", "volup", "voldown", "micmute", "spkmute", "eqtoggle", "eqnext", "open"];
function renderButtons() {
  const row = $("#key-row"); row.innerHTML = "";
  for (const k of ROWS) { const d = document.createElement("span"); d.className = "key"; d.dataset.key = k; d.textContent = t("k_" + k); row.appendChild(d); }
  const tb = $("#bt-table"); tb.innerHTML = "";
  const head = document.createElement("div"); head.className = "bt-row head";
  head.innerHTML = "<span></span>" + SLOTS.map(() => "<span></span>").join("");
  ["bt_single", "bt_double", "bt_triple", "bt_hold"].forEach((k, i) => head.children[i + 1].textContent = t(k));
  tb.appendChild(head);
  for (const k of ROWS) {
    const i = KEYS.indexOf(k);
    const r = document.createElement("div"); r.className = "bt-row";
    const changed = S.buttons.single[i] !== "default" || S.buttons.double[i] !== "none" || S.buttons.triple[i] !== "none" || S.buttons.hold[i] !== "default";
    r.classList.toggle("changed", changed);
    r.innerHTML = `<span class="bt-name"><strong></strong><small></small><small class="fw"></small></span>` + SLOTS.map(sl => `<span class="select-wrap"><select data-slot="${sl}" aria-label=""></select></span>`).join("");
    r.querySelector("strong").textContent = t("k_" + k);
    r.querySelector("small").textContent = t("kd_" + k);
    const fw = r.querySelector(".fw"); fw.textContent = T[S.lang]["kf_" + k] ? t("kf_" + k) : ""; fw.hidden = !fw.textContent;
    if (k === "play") { const sl = document.createElement("small"); sl.className = "slow"; sl.textContent = t("kslow_play"); r.querySelector(".bt-name").appendChild(sl); }
    for (const slot of SLOTS) {
      const list = slot === "single" ? SINGLE : slot === "hold" ? HOLD : DOUBLE;
      const sel = r.querySelector(`select[data-slot=${slot}]`);
      if (slot === "hold" && k !== "volup" && k !== "voldown") {           // the headset doesn't report these holds
        const na = document.createElement("span"); na.className = "na"; na.textContent = t("hold_na"); na.title = t("hold_na_d");
        sel.parentElement.replaceWith(na); continue;
      }
      sel.setAttribute("aria-label", t("k_" + k) + " – " + t("bt_" + slot));
      for (const a of list) {
        const o = document.createElement("option"); o.value = a;
        o.textContent = t(a === "none" && slot !== "single" && slot !== "hold" ? "a_nodouble"
                       : a === "default" && slot === "hold" ? (k === "volup" || k === "voldown" ? "a_holddefault" : "a_none") : "a_" + a);
        if (a === "none" && slot === "hold" && k !== "volup" && k !== "voldown") continue;   // same as "default" there
        sel.appendChild(o);
      }
      sel.value = S.buttons[slot][i];
      sel.addEventListener("change", () => { S.buttons[slot][i] = sel.value; send("buttonSet", { key: k, slot, action: sel.value }); renderButtons(); });
    }
    tb.appendChild(r);
  }
  const fl = $("#fixed-list"); fl.innerHTML = "";
  for (const k of ["fx_1", "fx_2", "fx_3"]) { const li = document.createElement("li"); li.textContent = t(k); fl.appendChild(li); }
}
// Holding Up / Down sends a press every ~150 ms: count them so the test shows "held".
let pressRun = { key: null, n: 0, last: 0 };
function countPress(key) {
  const now = performance.now();
  if (pressRun.key === key && now - pressRun.last < 260) pressRun.n++; else pressRun = { key, n: 1, last: now };
  pressRun.last = now;
  if (pressRun.n >= 3) $("#bt-last").textContent = t("k_" + key) + " · " + t("holding");
}
function onKey(key, down, ms) {
  const k = $(`#key-row .key[data-key=${key}]`); if (!k) return;
  k.classList.toggle("down", down);
  if (down) { k.classList.remove("flash"); void k.offsetWidth; k.classList.add("flash"); $("#bt-last").textContent = t("k_" + key); $("#bt-last").classList.add("on"); }
  else countPress(key);
}
$("#bt-reset").addEventListener("click", async () => {
  if (!await ask({ title: t("reset_title"), text: t("bt_map"), ok: t("reset_title") })) return;
  S.buttons.single = KEYS.map(() => "default"); S.buttons.double = KEYS.map(() => "none");
  S.buttons.triple = KEYS.map(() => "none"); S.buttons.hold = KEYS.map(() => "default");
  send("buttonsReset", {}); renderButtons();
});
if (!isApp) document.addEventListener("keydown", e => { const m = { "+": "volup", "-": "voldown", " ": "play" }[e.key]; if (m && page === "buttons") { onKey(m, true); setTimeout(() => onKey(m, false), 150); } });

// ----- add a game -----
let gdPick = null;
$("#game-add").addEventListener("click", () => {
  gdPick = null;
  const sel = $("#gd-profile"); sel.innerHTML = "";
  for (const p of S.eq.profiles) { const o = document.createElement("option"); o.value = o.textContent = p.name; sel.appendChild(o); }
  const fps = S.eq.profiles.find(p => /fps/i.test(p.name)); if (fps) sel.value = fps.name;
  renderApps(isApp ? null : [{ exe: "valorant", title: "VALORANT" }, { exe: "cs2", title: "Counter-Strike 2" }, { exe: "spotify", title: "Spotify Premium" }]);
  send("gameApps", {});
  $("#gd-ok").disabled = true;
  $("#game-dialog").showModal();
});
function renderApps(apps) {
  const box = $("#app-list"); box.innerHTML = "";
  if (apps === null) return;
  if (!apps.length) { const p = document.createElement("p"); p.className = "muted"; p.textContent = t("gd_none"); box.appendChild(p); return; }
  for (const a of apps) {
    const b = document.createElement("button"); b.type = "button"; b.className = "app-item"; b.setAttribute("role", "option");
    b.innerHTML = "<strong></strong><small></small>";
    b.querySelector("strong").textContent = a.exe; b.querySelector("small").textContent = a.title;
    b.setAttribute("aria-selected", String(gdPick === a.exe));
    b.addEventListener("click", () => { gdPick = a.exe; $("#gd-ok").disabled = false; renderApps(apps); });
    box.appendChild(b);
  }
}
$("#gd-browse").addEventListener("click", e => { e.preventDefault(); send("gameBrowse", {}); });
$("#gd-cancel").addEventListener("click", e => { e.preventDefault(); $("#game-dialog").close(); });
$("#gd-ok").addEventListener("click", e => {
  e.preventDefault(); if (!gdPick) return;
  const profile = $("#gd-profile").value;
  send("gameAdd", { exe: gdPick, profile });
  if (!isApp) { S.games.rules = S.games.rules.filter(r => r.exe !== gdPick); S.games.rules.push({ exe: gdPick, profile }); renderSmart(); }
  $("#game-dialog").close();
});

function renderProfiles() {
  const chips = $("#home-chips"); chips.innerHTML = "";
  chips.classList.toggle("off", !S.eq.on);
  const list = $("#eq-list"); list.innerHTML = "";
  for (const p of S.eq.profiles) {
    const c = document.createElement("button");
    c.className = "chip"; c.textContent = p.name;
    c.setAttribute("aria-pressed", String(S.eq.on && p.name === S.eq.active));
    c.addEventListener("click", () => selectProfile(p.name, true));
    chips.appendChild(c);
    const r = document.createElement("button");
    r.className = "profile-item"; r.setAttribute("role", "option");
    r.setAttribute("aria-selected", String(p.name === S.eq.active));
    r.innerHTML = `<span class="mark"></span><span></span>${p.custom ? "" : `<span class="tag">${t("builtin")}</span>`}`;
    r.children[1].textContent = p.name;
    r.addEventListener("click", () => selectProfile(p.name, false));
    list.appendChild(r);
  }
  $("#eq-active-name").textContent = S.eq.active;
  $("#eq-protect").setAttribute("aria-pressed", String(prof().protect !== false));
  const custom = !!prof().custom;
  $("#pa-delete").disabled = !custom;
  $("#pa-delete").title = custom ? "" : t("builtin_locked");
  $("#home-eq-on").checked = $("#eq-on").checked = S.eq.on;
  $("#page-eq").classList.toggle("disabled-eq", !S.eq.on);
}
function selectProfile(name, turnOn) {
  S.eq.active = name; if (turnOn) S.eq.on = true;
  send("eqSelect", { name, on: S.eq.on });
  renderProfiles(); syncSliders(); drawCurve();
}
for (const id of ["#home-eq-on", "#eq-on"]) $(id).addEventListener("change", e => { S.eq.on = e.target.checked; send("eqOn", { on: S.eq.on }); renderProfiles(); drawCurve(); });

// ----- sliders -----
function slider(container, key, label, desc, min, max, step, value, fmt, onInput) {
  const id = "sl-" + key;
  const w = document.createElement("div"); w.className = "slider";
  w.innerHTML = `<label for="${id}">${label}<small>${desc}</small></label><output for="${id}"></output>
    <input type="range" id="${id}" min="${min}" max="${max}" step="${step}">`;
  const input = $("input", w), out = $("output", w);
  // Fill from zero: bipolar sliders (e.g. -12..+12) fill outward from the middle.
  const zero = min < 0 && max > 0 ? (-min) / (max - min) * 100 : 0;
  const paint = () => {
    const p = (input.value - min) / (max - min) * 100;
    input.style.setProperty("--a", Math.min(p, zero) + "%");
    input.style.setProperty("--b", Math.max(p, zero) + "%");
    out.textContent = fmt(+input.value);
  };
  input.value = value; paint();
  input.addEventListener("input", () => { paint(); onInput(+input.value); });
  container.appendChild(w);
  return { input, paint };
}

const eqSl = {};
function buildSliders() {
  const box = $("#eq-sliders"); box.innerHTML = "";
  const p = prof();
  const db = v => signed(v);
  eqSl.bass = slider(box, "bass", t("bass"), t("bass_d"), -12, 12, 1, p.bass, db, v => { prof().bass = v; changedEq(); });
  eqSl.mid = slider(box, "mid", t("mid"), t("mid_d"), -12, 12, 1, p.mid, db, v => { prof().mid = v; changedEq(); });
  eqSl.treble = slider(box, "treble", t("treble"), t("treble_d"), -12, 12, 1, p.treble, db, v => { prof().treble = v; changedEq(); });
  eqSl.balance = slider(box, "balance", t("balance"), t("balance_d"), -100, 100, 5, p.balance,
    v => v === 0 ? t("center") : (v < 0 ? t("left") + " " + -v : t("right") + " " + v), v => { prof().balance = v; changedEq(); });
  eqSl.preamp = slider(box, "preamp", t("level"), t("level_d"), -20, 6, 1, p.preamp, db, v => { prof().preamp = v; changedEq(); });

  const mb = $("#mic-sliders"); mb.innerHTML = "";
  const m = S.mic;
  const micSet = k => v => { m[k] = v; m.preset = "custom"; buildMicPresets(); renderSmart(); send("mic", { mic: m }); };
  slider(mb, "boost", t("boost"), t("boost_d"), 0, 20, 1, m.boost, db, micSet("boost"));
  slider(mb, "hum", t("hum"), t("hum_d"), 0, 150, 10, m.hum, v => v === 0 ? t("off") : v + " Hz", micSet("hum"));
  slider(mb, "body", t("body"), t("body_d"), -12, 12, 1, m.body, db, micSet("body"));
  slider(mb, "clarity", t("clarity"), t("clarity_d"), -12, 12, 1, m.clarity, db, micSet("clarity"));
  slider(mb, "bright", t("bright"), t("bright_d"), -12, 12, 1, m.bright, db, micSet("bright"));
  slider(mb, "noise", t("noise"), t("noise_d"), 0, 3, 1, m.noise, v => v === 0 ? t("off") : t("lv_" + v), micSet("noise"));
}
function syncSliders() {
  const p = prof();
  for (const k of ["bass", "mid", "treble", "balance", "preamp"]) { eqSl[k].input.value = p[k]; eqSl[k].paint(); }
}
function changedEq() { drawCurve(); send("eqEdit", { profile: prof() }); }
$("#eq-reset").addEventListener("click", async () => {
  if (!await ask({ title: t("reset_title"), text: t("confirm_profile", S.eq.active), ok: t("reset_title") })) return;
  const p = prof();
  if (isApp) { send("eqReset", { name: p.name }); return; }      // the app sends back the real defaults
  const d = DEFAULTS.find(x => x.name === p.name);
  Object.assign(p, d ? JSON.parse(JSON.stringify(d)) : { bands: Array(10).fill(0), bass: 0, mid: 0, treble: 0, balance: 0, preamp: 0 });
  syncSliders(); drawCurve();
});
$("#mic-reset").addEventListener("click", async () => {
  if (!await ask({ title: t("reset_title"), text: t("confirm_mic"), ok: t("reset_title") })) return;
  Object.assign(S.mic, { preset: "off", boost: 0, hum: 0, body: 0, clarity: 0, bright: 0, noise: 0, ai: false });
  send("micPreset", { id: "off" }); buildSliders(); buildMicPresets(); renderSmart();
});
$("#reset-all").addEventListener("click", async () => {
  if (await ask({ title: t("reset_all_title"), text: t("confirm_all"), ok: t("set_reset_btn"), danger: true })) send("resetAll", {});
});

// ----- profile actions -----
$("#pa-new").addEventListener("click", async () => {
  const n = await ask({ title: t("new_title"), input: t("new_name") }); if (!n) return;
  send("eqNew", { name: n });
  if (!isApp) demoAdd({ name: n, bands: Array(10).fill(0), bass: 0, mid: 0, treble: 0, balance: 0, preamp: 0, custom: true });
});
$("#pa-copy").addEventListener("click", async () => {
  const n = await ask({ title: t("copy_title"), input: S.eq.active + t("copy_suffix") }); if (!n) return;
  send("eqCopy", { name: n });
  if (!isApp) demoAdd({ ...JSON.parse(JSON.stringify(prof())), name: n, custom: true });
});
$("#pa-rename").addEventListener("click", async () => {
  const n = await ask({ title: t("rename_title"), input: S.eq.active, ok: t("save") }); if (!n || n === S.eq.active) return;
  send("eqRename", { name: n });
  if (!isApp) { prof().name = n; S.eq.active = n; renderProfiles(); }
});
$("#pa-delete").addEventListener("click", async () => {
  if (!prof().custom) { toast(t("builtin_locked")); return; }
  if (!await ask({ title: t("delete_title"), text: t("confirm_delete", S.eq.active), ok: t("delete"), danger: true })) return;
  send("eqDelete", {});
  if (!isApp) { const i = S.eq.profiles.indexOf(prof()); S.eq.profiles.splice(i, 1); S.eq.active = S.eq.profiles[Math.max(0, i - 1)].name; renderProfiles(); syncSliders(); drawCurve(); }
});
$("#pa-import").addEventListener("click", () => send("eqImport", {}));
$("#pa-export").addEventListener("click", () => send("eqExport", {}));
function demoAdd(p) { S.eq.profiles.push(p); S.eq.active = p.name; renderProfiles(); syncSliders(); drawCurve(); }

// ----- settings page -----
function renderSettings() {
  const st = S.settings;
  $("#set-auto").checked = st.autoSwitch; $("#set-warn").checked = st.lowWarn;
  $("#set-start").checked = st.startup; $("#set-discord").checked = st.discord;
  const eng = st.engine === true ? "ok" : st.engine === false ? "missing" : st.engine;
  const tag = $("#engine-tag");
  tag.textContent = t(eng === "ok" ? "tag_ok" : eng === "partial" ? "tag_partial" : "tag_missing"); tag.classList.toggle("bad", eng !== "ok");
  $("#engine-desc").textContent = t(eng === "ok" ? "engine_ok" : eng === "partial" ? "engine_partial" : "engine_missing");
  const fix = $("#engine-fix");
  fix.hidden = st.canFix === false;
  fix.textContent = t(eng === "ok" ? "engine_repair" : "engine_install");
}
for (const [id, key] of [["#set-auto", "autoSwitch"], ["#set-warn", "lowWarn"], ["#set-start", "startup"], ["#set-discord", "discord"]])
  $(id).addEventListener("change", e => { S.settings[key] = e.target.checked; send("setting", { key, value: e.target.checked }); renderSmart(); });
$("#engine-fix").addEventListener("click", () => send("engineFix", {}));
$("#discord-teach").addEventListener("click", async e => {
  e.preventDefault();
  if (!await ask({ title: t("discord_title"), text: t("discord_steps"), ok: t("discord_start") })) return;
  send("discordTeach", {});
  toast(t("discord_wait"));
  if (!isApp) setTimeout(() => { S.settings.discord = true; renderSettings(); toast(t("discord_done")); }, 3000);
});
$("#home-make-default").addEventListener("click", () => send("makeDefault", {}));

function buildMicPresets() {
  const box = $("#mic-presets"); box.innerHTML = "";
  for (const id of ["off", "studio", "louder", "clear", "warm", "fan"]) {
    const b = document.createElement("button"); b.textContent = t("p_" + id);
    b.setAttribute("aria-pressed", String(S.mic.preset === id));
    b.addEventListener("click", () => { S.mic.preset = id; send("micPreset", { id }); buildMicPresets(); });
    box.appendChild(b);
  }
}

// ----- record & listen (demo animates; the app reports real progress) -----
$("#mic-test").addEventListener("click", () => {
  const btn = $("#mic-test"); if (btn.disabled) return;
  if (isApp) { send("micTest", {}); return; }
  btn.disabled = true; btn.classList.add("recording");
  let s = 10;
  const tick = () => {
    $("#mic-test-label").textContent = s > 5 ? t("rec", s - 5) : t("play", s);
    if (s-- > 0) setTimeout(tick, 1000);
    else { btn.disabled = false; btn.classList.remove("recording"); $("#mic-test-label").textContent = t("test_btn"); }
  };
  tick();
});

// ----- EQ curve -----
// Same filters the sound engine uses: 10 peaking bands (Q 1.41) + bass shelf 105 Hz, mid peak 1 kHz, treble shelf 8 kHz.
const FS = 48000;
function biquad(type, f0, gain, q) {
  const A = Math.pow(10, gain / 40), w = 2 * Math.PI * f0 / FS, cs = Math.cos(w), sn = Math.sin(w);
  let b0, b1, b2, a0, a1, a2;
  if (type === "pk") {
    const al = sn / (2 * q);
    b0 = 1 + al * A; b1 = -2 * cs; b2 = 1 - al * A; a0 = 1 + al / A; a1 = -2 * cs; a2 = 1 - al / A;
  } else {
    const al = sn / 2 * Math.SQRT2, sq = 2 * Math.sqrt(A) * al;
    if (type === "ls") {
      b0 = A * ((A + 1) - (A - 1) * cs + sq); b1 = 2 * A * ((A - 1) - (A + 1) * cs); b2 = A * ((A + 1) - (A - 1) * cs - sq);
      a0 = (A + 1) + (A - 1) * cs + sq; a1 = -2 * ((A - 1) + (A + 1) * cs); a2 = (A + 1) + (A - 1) * cs - sq;
    } else {
      b0 = A * ((A + 1) + (A - 1) * cs + sq); b1 = -2 * A * ((A - 1) + (A + 1) * cs); b2 = A * ((A + 1) + (A - 1) * cs - sq);
      a0 = (A + 1) - (A - 1) * cs + sq; a1 = 2 * ((A - 1) - (A + 1) * cs); a2 = (A + 1) - (A - 1) * cs - sq;
    }
  }
  return [b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0];
}
function magDb(c, f) {
  const w = 2 * Math.PI * f / FS, c1 = Math.cos(w), s1 = Math.sin(w), c2 = Math.cos(2 * w), s2 = Math.sin(2 * w);
  const nr = c[0] + c[1] * c1 + c[2] * c2, ni = -(c[1] * s1 + c[2] * s2);
  const dr = 1 + c[3] * c1 + c[4] * c2, di = -(c[3] * s1 + c[4] * s2);
  return 10 * Math.log10((nr * nr + ni * ni) / (dr * dr + di * di));
}
function filters(p) {
  const fs = FREQS.map((f, i) => biquad("pk", f, p.bands[i], 1.41));
  if (p.bass) fs.push(biquad("ls", 105, p.bass));
  if (p.mid) fs.push(biquad("pk", 1000, p.mid, 0.7));
  if (p.treble) fs.push(biquad("hs", 8000, p.treble));
  return fs;
}

let W = 900, H = 320;
const PAD_L = 34, PAD_R = 18, PAD_T = 18, PAD_B = 26, DB = 15;
const fx = f => PAD_L + (Math.log10(f / 20) / Math.log10(20000 / 20)) * (W - PAD_L - PAD_R);
const dy = d => PAD_T + (1 - (d + DB) / (2 * DB)) * (H - PAD_T - PAD_B);
const yd = y => (1 - (y - PAD_T) / (H - PAD_T - PAD_B)) * 2 * DB - DB;
const NS = "http://www.w3.org/2000/svg";
const el = (n, a = {}, parent) => { const e = document.createElementNS(NS, n); for (const k in a) e.setAttribute(k, a[k]); if (parent) parent.appendChild(e); return e; };

let dragging = -1, dragStart = null;
function drawCurve() {
  const svg = $("#curve");
  if (!svg.clientWidth) return;            // page hidden
  W = svg.clientWidth; H = svg.clientHeight;
  svg.setAttribute("viewBox", `0 0 ${W} ${H}`);
  svg.innerHTML = "";
  const defs = el("defs", {}, svg);
  const g = el("linearGradient", { id: "curveFill", x1: 0, y1: 0, x2: 0, y2: 1 }, defs);
  el("stop", { offset: "0", "stop-color": getComputedStyle(document.documentElement).getPropertyValue("--accent").trim(), "stop-opacity": ".28" }, g);
  el("stop", { offset: "1", "stop-color": "#000", "stop-opacity": "0" }, g);

  const grid = el("g", { class: "grid" }, svg), axis = el("g", { class: "axis" }, svg);
  for (const d of [-12, -6, 0, 6, 12]) {
    el("line", { x1: PAD_L, x2: W - PAD_R, y1: dy(d), y2: dy(d), class: d === 0 ? "zero" : "" }, grid);
    el("text", { x: 4, y: dy(d) + 4 }, axis).textContent = (d > 0 ? "+" : "") + d;
  }
  for (const f of [20, 50, 100, 200, 500, 1000, 2000, 5000, 10000, 20000]) {
    el("line", { x1: fx(f), x2: fx(f), y1: PAD_T, y2: H - PAD_B }, grid);
    el("text", { x: fx(f), y: H - 8, "text-anchor": "middle" }, axis).textContent = f >= 1000 ? f / 1000 + "k" : f;
  }

  const p = prof(), fl = filters(p);
  const total = f => fl.reduce((s, c) => s + magDb(c, f), 0);
  let path = "";
  for (let i = 0; i <= 240; i++) {
    const f = 20 * Math.pow(1000, i / 240);
    const d = total(f);
    path += (i ? "L" : "M") + fx(f).toFixed(1) + "," + dy(Math.max(-DB, Math.min(DB, d))).toFixed(1);
  }
  el("path", { d: path + `L${fx(20000)},${dy(-DB)}L${fx(20)},${dy(-DB)}Z`, class: "fill" }, svg);
  el("path", { d: path, class: "line" }, svg);

  FREQS.forEach((f, i) => {
    const h = el("g", { class: "handle" + (dragging === i ? " drag" : ""), tabindex: 0, role: "slider",
      "aria-label": (f >= 1000 ? f / 1000 + " kHz" : f + " Hz"), "aria-valuemin": -12, "aria-valuemax": 12, "aria-valuenow": p.bands[i] }, svg);
    // The handle sits exactly on the drawn curve; dragging moves its band by the mouse distance.
    const x = fx(f), y = dy(Math.max(-DB, Math.min(DB, total(f))));
    if (Math.abs(total(f)) > 0.05) el("line", { x1: x, x2: x, y1: dy(0), y2: y, class: "stem" }, h);
    el("circle", { cx: x, cy: y, r: 16, class: "hit" }, h);
    el("circle", { cx: x, cy: y, r: dragging === i ? 7 : 5.5, class: "dot" }, h);
    el("text", { x, y: y - 14 }, h).textContent = signed(p.bands[i], "");
    h.addEventListener("pointerdown", e => {
      if (!S.eq.on) return;
      dragging = i; dragStart = { y: e.clientY, gain: p.bands[i] };
      svg.setPointerCapture(e.pointerId); drawCurve();
    });
    h.addEventListener("dblclick", () => { p.bands[i] = 0; changedEq(); });
    h.addEventListener("keydown", e => {
      const step = e.shiftKey ? 3 : 1;
      if (e.key === "ArrowUp") p.bands[i] = Math.min(12, p.bands[i] + step);
      else if (e.key === "ArrowDown") p.bands[i] = Math.max(-12, p.bands[i] - step);
      else if (e.key === "0") p.bands[i] = 0;
      else return;
      e.preventDefault(); changedEq();
      requestAnimationFrame(() => $$("#curve .handle")[i].focus());
    });
  });
}
$("#curve").addEventListener("pointermove", e => {
  if (dragging < 0) return;
  const pxPerDb = (H - PAD_T - PAD_B) / (2 * DB);
  const raw = dragStart.gain + (dragStart.y - e.clientY) / pxPerDb;
  const v = Math.round(Math.max(-12, Math.min(12, raw)) * 2) / 2;
  if (v !== prof().bands[dragging]) { prof().bands[dragging] = v; changedEq(); }
});
new ResizeObserver(() => { if (page === "eq" && dragging < 0) drawCurve(); }).observe($("#curve"));
const endDrag = () => { if (dragging >= 0) { dragging = -1; drawCurve(); } };
$("#curve").addEventListener("pointerup", endDrag);
$("#curve").addEventListener("pointercancel", endDrag);

// ----- host bridge -----
function renderAll() { renderStatus(); renderProfiles(); renderSmart(); renderButtons(); drawRing(); }

$("#eq-protect").addEventListener("click", e => {
  const b = e.currentTarget, on = b.getAttribute("aria-pressed") !== "true";
  b.setAttribute("aria-pressed", String(on)); prof().protect = on; send("eqProtect", { on });
});

// mic level: the app sends real levels; the demo animates a voice-like signal
const meterBars = $$("#mic-meter i");
function showLevel(lvl) {
  const n = Math.round(lvl * meterBars.length);
  meterBars.forEach((b, i) => { b.classList.toggle("on", i < n); b.classList.toggle("hot", i >= meterBars.length - 2); });
}
if (!isApp && !matchMedia("(prefers-reduced-motion: reduce)").matches) {
  let ph = 0;
  setInterval(() => { ph += 0.35; showLevel(S.micMuted ? 0 : Math.max(0, Math.sin(ph) * 0.45 + Math.random() * 0.35)); }, 120);
}
if (isApp) {
  window.chrome.webview.addEventListener("message", e => {
    const m = e.data;
    if (m.type === "state") { Object.assign(S, m.state); applyLang(); }
    else if (m.type === "status") { Object.assign(S, m.status); renderStatus(); if (page === "eq") drawCurve(); }
    else if (m.type === "go") go(m.page);
    else if (m.type === "idle") document.documentElement.classList.toggle("idle", m.idle);
    else if (m.type === "toast") toast(m.text, m.kind);
    else if (m.type === "discordTaught") toast(t("discord_done"));
    else if (m.type === "spatial") { S.spatial = m.spatial; renderSmart(); }
    else if (m.type === "surround") onSurround(m.pos);
    else if (m.type === "button") onKey(m.key, m.down, m.ms);
    else if (m.type === "gameApps") renderApps(m.apps);
    else if (m.type === "gameBrowsed" && m.exe) { gdPick = m.exe; renderApps([{ exe: m.exe, title: "" }]); $("#gd-ok").disabled = false; }
    else if (m.type === "level") showLevel(m.value);
    else if (m.type === "micTest") {
      const btn = $("#mic-test");
      btn.disabled = m.phase !== "done"; btn.classList.toggle("recording", m.phase === "rec");
      $("#mic-test-label").textContent = m.phase === "rec" ? t("rec", m.left) : m.phase === "play" ? t("play", m.left) : t("test_btn");
    }
  });
  send("ready", {});
}

// ----- demo switcher (browser only) -----
$$(".demo-bar button").forEach(b => b.addEventListener("click", () => {
  S.mode = b.dataset.demo;
  const hist = [100, 92, 85, 77, 70, 61, 52, 44, 37, 30, 24, 18];
  S.battery = S.mode === "bt" ? { value: 18, live: true, ageMin: 0, hoursLeft: 3, history: hist }
            : S.mode === "none" ? { value: -1 }
            : { value: 60, live: false, ageMin: 42, hoursLeft: 14, history: [100, 97, 94, 92, 88, 85, 83, 80, 77, 75, 73, 70, 68, 66, 64, 62, 60] };
  renderStatus(); if (page === "eq") drawCurve();
}));

applyLang();
