/* الراعي — الواجهة الرئيسية: التنقل + الخدمات (الكتاب المقدس، الأجبية، السنكسار، المدائح، الألحان، القارئ) */
(function () {
  'use strict';

  const ICONS = {"home": "<path d=\"M3 11l9-8 9 8M5 10v10h14V10\"/><path d=\"M10 20v-6h4v6\"/>", "chat": "<path d=\"M21 12a8 8 0 01-11.6 7.1L4 20l1.1-4.6A8 8 0 1121 12z\"/>", "bible": "<path d=\"M4 5.5A2.5 2.5 0 016.5 3H20v16H6.5A2.5 2.5 0 004 21.5z\"/><path d=\"M12 7v8M9 10h6\"/>", "agpeya": "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 7v5l3 2\"/>", "saints": "<ellipse cx=\"12\" cy=\"4\" rx=\"3.6\" ry=\"1.1\"/><circle cx=\"12\" cy=\"10\" r=\"3.2\"/><path d=\"M5.5 21a6.5 6.5 0 0113 0\"/>", "praise": "<path d=\"M12 3l2.6 5.6 6.1.7-4.5 4.2 1.2 6L12 16.5 6.6 19.5l1.2-6L3.3 9.3l6.1-.7z\"/>", "hymns": "<path d=\"M9 18V5l11-2v13\"/><circle cx=\"6\" cy=\"18\" r=\"3\"/><circle cx=\"17\" cy=\"16\" r=\"3\"/>", "church": "<path d=\"M12 2v4M10 4h4M5 21V12l7-5 7 5v9zM10 21v-5h4v5\"/>", "calendar": "<rect x=\"3\" y=\"5\" width=\"18\" height=\"16\" rx=\"2\"/><path d=\"M3 10h18M8 3v4M16 3v4\"/>"};
  const q = s => document.querySelector(s);
  const INTERNAL = ['st-takla.org', 'www.st-takla.org', 'stmarkos.org', 'www.stmarkos.org'];

  /* ---------- نصوص الأقسام ---------- */
  const S = {
    ar: {
      kicker: 'سلام ونعمة', heroSub: 'رفيقك الكنسي: الكتاب المقدس، الأجبية، السنكسار، المدائح والألحان — ومساعد يجيب عن أسئلتك.',
      askPh: 'اسأل الراعي… مثلاً: ما معنى الصوم الكبير؟', askBtn: 'اسأل',
      today: 'اليوم', copticDate: 'التاريخ القبطي', nowTitle: 'الآن', services: 'الخدمات', servicesSub: 'كل ما تحتاجه في مكان واحد',
      prayerNow: 'صلاة الساعة', prayerNext: 'التالية', openPrayer: 'افتح الصلاة', votd: 'آية اليوم', openBible: 'افتح الكتاب المقدس',
      synaxToday: 'سنكسار اليوم', synaxOpen: 'اقرأ سير قديسي اليوم',
      t_chat: 'اسأل الراعي', d_chat: 'مساعد ذكي يجيب عن أسئلتك الكنسية والعامة ويبحث في مكتبة الكنيسة.',
      t_bible: 'الكتاب المقدس', d_bible: 'اقرأ وابحث في الكتاب المقدس، ظلّل الآيات واطلب شرحها.',
      t_agpeya: 'الأجبية', d_agpeya: 'صلوات السبع ساعات مع تنبيه بالساعة الحالية.',
      t_saints: 'سير القديسين', d_saints: 'سنكسار اليوم حسب التاريخ القبطي، وقاموس القديسين والآباء.',
      t_praise: 'مدائح القديسين', d_praise: 'مئات المدائح المكتوبة للعذراء والقديسين والشهداء، مع بحث سريع.',
      t_hymns: 'الألحان', d_hymns: 'كلمات الألحان وتسجيلاتها في مكتبة واحدة.',
      t_library: 'مكتبة الكنيسة', d_library: 'القداسات، التفسير، أسئلة العقيدة والكتاب المقدس، والطقس.',
      serviceMassesD: 'قداسات وقراءات كنسية داخل الموقع.', serviceTheologyD: 'إجابات وموضوعات الإيمان والعقيدة.', serviceBibleQuestionsD: 'إجابات على أسئلة الكتاب المقدس.', serviceRitesD: 'شرح طقوس الكنيسة ومواسمها.', serviceCommentaryD: 'تفاسير الكتاب المقدس للقراءة داخل الراعي.',
      categoryLabel: 'قسم', articleLabel: 'موضوع', audioLabel: 'تسجيل صوتي',
      t_read: 'القراءات اليومية', d_read: 'قراءات القطمارس اليومية للكنيسة.',
      t_church: 'كنيستنا', d_church: 'آية اليوم والتأملات والقصص من كنيسة مارمرقس مصر الجديدة.',
      footVerse: 'الرب راعيَّ فلا يعوزني شيء', bibleSub: 'ترجمة فان دايك (٦٦ سفرًا). النص من مصدر مفتوح.',
      ot: 'العهد القديم', nt: 'العهد الجديد', bibleSearchPh: 'ابحث في الكتاب المقدس…', search: 'بحث', cont: 'تابع القراءة', chapter: 'أصحاح',
      books: 'الأسفار', chapters: 'الأصحاحات', prev: 'السابق', next: 'التالي', copy: 'نسخ', copied: 'تم النسخ', hl: 'تظليل', ask: 'اسأل الراعي',
      explain: 'اشرح الأصحاح', results: 'نتيجة', noResults: 'لا توجد نتائج.', bibleFail: 'تعذّر تحميل نص الكتاب المقدس.', retry: 'إعادة المحاولة',
      loading: 'جارٍ التحميل…', bibleNote: 'ملاحظة: ترجمة فان دايك تضم ٦٦ سفرًا، ولا تتضمن الأسفار القانونية الثانية.',
      agpeyaSub: 'سبع صلوات على مدار اليوم. اضغط على الساعة لتفتح صلاتها.', now: 'الآن', open: 'افتح', fullAgpeya: 'الأجبية كاملة',
      audioAgpeya: 'الأجبية المسموعة', prayers: 'صلوات متنوعة', psalms: 'المزامير', psalmsD: 'اقرأ المزامير من الكتاب المقدس',
      fullAgpeyaD: 'فهرس الأجبية مع كل الساعات', audioD: 'استمع وحمّل صلوات الأجبية', prayersD: 'قبل الاعتراف وبعده، قبل التناول وبعده، صلوات الطعام والدراسة…',
      h1: 'باكر — الساعة الأولى', h1d: 'قيامة الرب، وبداية يوم جديد', h3: 'الساعة الثالثة', h3d: 'حلول الروح القدس',
      h6: 'الساعة السادسة', h6d: 'صلب الرب يسوع', h9: 'الساعة التاسعة', h9d: 'موت المسيح على الصليب',
      h11: 'الغروب — الحادية عشرة', h11d: 'إنزال جسد الرب من على الصليب', h12: 'النوم — الثانية عشرة', h12d: 'دفن الرب في القبر',
      h0: 'نصف الليل', h0d: 'المجيء الثاني للرب',
      saintsSub: 'سنكسار الكنيسة القبطية حسب أيام الشهور القبطية.', readToday: 'اقرأ سنكسار اليوم', openMonth: 'فهرس الشهر',
      pickDay: 'اختر يومًا آخر', month: 'الشهر', day: 'اليوم', go: 'اذهب', monthsT: 'الشهور القبطية', moreSaints: 'سير ومراجع',
      dict: 'قاموس القديسين', dictD: 'سير قديسي الكنيسة وآبائها', popes: 'سير البطاركة', popesD: 'تاريخ باباوات الإسكندرية', bishops: 'الآباء الأساقفة', monks: 'الآباء الرهبان',
      markT: 'مارمرقس الرسول', markD: 'كاروز الديار المصرية', chars: 'الشخصيات', charsD: 'الفهرس العام لقسم الشخصيات',
      praiseSub: 'ابحث في المدائح المكتوبة باسم القديس أو بكلمات من المدحة.', praisePh: 'ابحث: العذراء، الأنبا أنطونيوس، مارجرجس…', allPraise: 'كل المدائح',
      praiseCount: 'مدحة', praiseEmpty: 'تعذّر تحميل فهرس المدائح الآن. حاول مرة أخرى.',
      hymnsSub: 'تصفح كلمات الألحان واستمع إلى تسجيلاتها داخل الراعي.', tabTexts: 'كلمات الألحان', tabAudio: 'تسجيلات مسموعة',
      librarySub: 'محتوى كنسي منظم للقراءة والاستماع داخل الراعي.', libraryHome: 'اختر خدمة للبدء.',
      serviceMasses: 'القداسات', serviceTheology: 'أسئلة العقيدة', serviceBibleQuestions: 'أسئلة الكتاب المقدس', serviceRites: 'الطقس الكنسي', serviceCommentary: 'تفسير الكتاب المقدس',
      openContent: 'افتح', contentSearch: 'ابحث في المحتوى', contentBack: 'رجوع للأقسام', sourceCredit: 'المحتوى متاح للقراءة داخل الراعي.', commentaryCredit: 'تفاسير الكتاب المقدس للقراءة داخل الراعي.', noContent: 'لا يوجد محتوى في هذه الصفحة.', contentFail: 'تعذر تحميل المحتوى الآن. حاول مرة أخرى.',
      hymnOpen: 'فتح', hymnListen: 'استمع', hymnRecordings: 'التسجيلات', hymnSearch: 'ابحث في الألحان', hymnPlayFail: 'تعذر تشغيل التسجيل الآن.', legacyAudioFail: 'تعذر تشغيل التسجيل القديم. يلزم توفر FFmpeg في بيئة التشغيل.',
      epsal: 'الإبصلمودية', epsalD: 'تسبحة نصف الليل، الهوسات، الإبصاليات والذكصولوجيات', khol: 'الخولاجي', kholD: 'نصوص القداسات (الباسيلي، الغريغوري، الكيرلسي)',
      deacon: 'خدمة الشماس', deaconD: 'ردود ومرد الشماس في الصلوات', epsalia: 'الإبصاليات السنوية', epsaliaD: 'إبصاليات واطس وآدام', allLyrics: 'أرشيف كلمات الترانيم',
      allLyricsD: 'مكتبة الترانيم المكتوبة', hymnAudio: 'الألحان القبطية', hymnAudioD: 'تعليم وألحان بصوت المعلم', tasbeha: 'التسبحة القبطية', tasbehaD: 'تسبحة نصف الليل والكيهكية',
      masses: 'القداسات', massesD: 'قداسات مسموعة', carols: 'الترانيم', carolsD: 'ترانيم وتسابيح',
      churchSub: 'من موقع كنيسة مارمرقس مصر الجديدة.', verseDay: 'آية اليوم', reflections: 'تأملات', reflD: 'تأملات روحية قصيرة', bookMonth: 'كتاب الشهر', bookMonthD: 'كتاب مختار للقراءة',
      stories: 'قصص قصيرة', storiesD: 'قصص مؤثرة هادفة', sunday: 'خدمة مدارس الأحد', sundayD: 'التربية الكنسية للأطفال', churchSite: 'موقع الكنيسة', churchSiteD: 'الصفحة الرئيسية للموقع',
      back: 'رجوع', original: 'الأصل', filter: 'تصفية داخل الصفحة…', askPage: 'اسأل الراعي', more: 'عرض المزيد', fontMinus: 'أصغر', fontPlus: 'أكبر',
      readFail: 'تعذّر عرض هذه الصفحة هنا.', noMatch: 'لا توجد نتائج مطابقة للتصفية.', clear: 'إلغاء التصفية', explainPage: 'اشرح لي باختصار ما في هذه الصفحة'
    },
    en: {
      kicker: 'Peace and grace', heroSub: 'Your church companion: Bible, Agpeya, Synaxarium, praises and hymns — plus an assistant for your questions.',
      askPh: 'Ask Al-Raai… e.g. What is the Great Lent?', askBtn: 'Ask',
      today: 'Today', copticDate: 'Coptic date', nowTitle: 'Now', services: 'Services', servicesSub: 'Everything in one place',
      prayerNow: 'Prayer hour', prayerNext: 'Next', openPrayer: 'Open prayer', votd: 'Verse of the day', openBible: 'Open the Bible',
      synaxToday: 'Synaxarium today', synaxOpen: 'Read today\'s saints',
      t_chat: 'Ask the Shepherd', d_chat: 'A smart assistant for church and general questions, searching the church library.',
      t_bible: 'Holy Bible', d_bible: 'Read and search the Bible, highlight verses and ask for explanations.',
      t_agpeya: 'Agpeya', d_agpeya: 'The seven hours of prayer, with the current hour highlighted.',
      t_saints: 'Lives of Saints', d_saints: 'Today\'s Synaxarium by Coptic date, plus saints and fathers dictionary.',
      t_praise: 'Saints\' Praises', d_praise: 'Hundreds of written praises for the Virgin, saints and martyrs, with quick search.',
      t_hymns: 'Hymns', d_hymns: 'Hymn texts and recordings in one library.',
      t_library: 'Church Library', d_library: 'Masses, Bible commentary, doctrine and Bible Q&A, and church rites.',
      serviceMassesD: 'Masses and church readings, available inside the app.', serviceTheologyD: 'Answers and topics about faith and doctrine.', serviceBibleQuestionsD: 'Answers to questions about the Bible.', serviceRitesD: 'Explanations of church rites and seasons.', serviceCommentaryD: 'Bible commentaries to read inside Al-Raai.',
      categoryLabel: 'Section', articleLabel: 'Article', audioLabel: 'Audio recording',
      t_read: 'Daily Readings', d_read: 'The daily Katamaros readings.',
      t_church: 'Our Church', d_church: 'Verse of the day, reflections and stories from St. Mark Church, Heliopolis.',
      footVerse: 'The Lord is my shepherd; I shall not want', bibleSub: 'Smith–Van Dyke Arabic (66 books). Text from an open source.',
      ot: 'Old Testament', nt: 'New Testament', bibleSearchPh: 'Search the Bible…', search: 'Search', cont: 'Continue reading', chapter: 'Chapter',
      books: 'Books', chapters: 'Chapters', prev: 'Previous', next: 'Next', copy: 'Copy', copied: 'Copied', hl: 'Highlight', ask: 'Ask Al-Raai',
      explain: 'Explain chapter', results: 'results', noResults: 'No results.', bibleFail: 'Could not load the Bible text.', retry: 'Try again',
      loading: 'Loading…', bibleNote: 'Note: Van Dyke has 66 books and does not include the deuterocanonical books.',
      agpeyaSub: 'Seven prayers through the day. Tap an hour to open its prayer.', now: 'Now', open: 'Open', fullAgpeya: 'Full Agpeya',
      audioAgpeya: 'Audio Agpeya', prayers: 'Other prayers', psalms: 'Psalms', psalmsD: 'Read the Psalms from the Bible',
      fullAgpeyaD: 'Agpeya index with all hours', audioD: 'Listen to and download Agpeya prayers', prayersD: 'Before/after confession and communion, meals, study…',
      h1: 'Prime — 1st hour', h1d: 'The Resurrection, a new day begins', h3: 'Terce — 3rd hour', h3d: 'Descent of the Holy Spirit',
      h6: 'Sext — 6th hour', h6d: 'The Crucifixion', h9: 'None — 9th hour', h9d: 'The death of Christ',
      h11: 'Vespers — 11th hour', h11d: 'Taking the body down from the Cross', h12: 'Compline — 12th hour', h12d: 'The burial of the Lord',
      h0: 'Midnight', h0d: 'The Second Coming',
      saintsSub: 'The Coptic Synaxarium by day of the Coptic months.', readToday: 'Read today\'s Synaxarium', openMonth: 'Month index',
      pickDay: 'Pick another day', month: 'Month', day: 'Day', go: 'Go', monthsT: 'Coptic months', moreSaints: 'Lives & references',
      dict: 'Saints dictionary', dictD: 'Lives of the saints and fathers', popes: 'Lives of the Popes', popesD: 'History of the Alexandrian popes', bishops: 'Bishops', monks: 'Monks',
      markT: 'St. Mark the Apostle', markD: 'Evangelist of Egypt', chars: 'Figures', charsD: 'Index of church figures',
      praiseSub: 'Search written praises by saint name or by words from the praise.', praisePh: 'Search: Virgin, St. Antony, St. George…', allPraise: 'All praises',
      praiseCount: 'praises', praiseEmpty: 'Could not load the praises index now. Please try again.',
      hymnsSub: 'Browse hymn texts and listen to recordings inside Al-Raai.', tabTexts: 'Hymn texts', tabAudio: 'Audio recordings',
      librarySub: 'Church content organized for reading and listening inside Al-Raai.', libraryHome: 'Choose a service to begin.',
      serviceMasses: 'Masses', serviceTheology: 'Doctrine Q&A', serviceBibleQuestions: 'Bible Q&A', serviceRites: 'Church Rites', serviceCommentary: 'Bible Commentary',
      openContent: 'Open', contentSearch: 'Search this content', contentBack: 'Back to sections', sourceCredit: 'Available to read inside Al-Raai.', commentaryCredit: 'Bible commentaries to read inside Al-Raai.', noContent: 'There is no content on this page.', contentFail: 'Content is unavailable right now. Please try again.',
      hymnOpen: 'Open', hymnListen: 'Listen', hymnRecordings: 'Recordings', hymnSearch: 'Search hymns', hymnPlayFail: 'This recording could not be played.', legacyAudioFail: 'This older recording requires FFmpeg in the runtime environment.',
      epsal: 'Psalmody', epsalD: 'Midnight praise, Hoosat, Epsalies and Doxologies', khol: 'Khoulagy', kholD: 'Liturgy texts (Basil, Gregory, Cyril)',
      deacon: 'Deacon\'s service', deaconD: 'Deacon\'s responses in the prayers', epsalia: 'Annual Epsalies', epsaliaD: 'Watos and Adam epsalies', allLyrics: 'Lyrics archive',
      allLyricsD: 'Written spiritual songs library', hymnAudio: 'Coptic hymns', hymnAudioD: 'Teaching and hymns by the cantor', tasbeha: 'Coptic Tasbeha', tasbehaD: 'Midnight and Kiahk praise',
      masses: 'Liturgies', massesD: 'Audio liturgies', carols: 'Songs', carolsD: 'Songs and praises',
      churchSub: 'From St. Mark Church, Heliopolis.', verseDay: 'Verse of the day', reflections: 'Reflections', reflD: 'Short spiritual reflections', bookMonth: 'Book of the month', bookMonthD: 'A selected book to read',
      stories: 'Short stories', storiesD: 'Meaningful short stories', sunday: 'Sunday School', sundayD: 'Church education for children', churchSite: 'Church website', churchSiteD: 'Website home page',
      back: 'Back', original: 'Original', filter: 'Filter this page…', askPage: 'Ask Al-Raai', more: 'Show more', fontMinus: 'Smaller', fontPlus: 'Larger',
      readFail: 'This page could not be displayed here.', noMatch: 'No matches for the filter.', clear: 'Clear filter', explainPage: 'Briefly explain what this page says'
    }
  };
  const s = k => (S[lang] && S[lang][k]) ?? S.ar[k] ?? k;

  const MONTHS = {
    ar: ['توت', 'بابه', 'هاتور', 'كيهك', 'طوبة', 'أمشير', 'برمهات', 'برمودة', 'بشنس', 'بؤونة', 'أبيب', 'مسرى', 'النسيء'],
    en: ['Tout', 'Baba', 'Hatour', 'Kiahk', 'Toba', 'Amshir', 'Baramhat', 'Baramouda', 'Bashans', 'Paona', 'Abib', 'Mesra', 'Nasie']
  };

  const URLS = {
    agpeya: 'https://st-takla.org/Agpeya_.html',
    agpeyaAudio: 'https://st-takla.org/Multimedia/006-Agpeya-index.html',
    prayers: 'https://st-takla.org/Prayers-Slawat/Online-Coptic-Prayer-Book-01-Index_.html',
    readings: 'https://st-takla.org/zJ/index.php/ar-readings-katamares',
    saintsDict: 'https://st-takla.org/Saints/Coptic-Saint-Hagiography-Kediseen-00-index.html',
    popes: 'https://st-takla.org/Saints/Coptic-Synaxarium-Orthodox-Saints-Biography-00-Coptic-Orthodox-Popes/Coptic-Popes-History_000-index_.html',
    bishops: 'https://st-takla.org/Saints/bishops/index.html',
    monks: 'https://st-takla.org/characters/monk-father/index.html',
    chars: 'https://st-takla.org/characters/index.html',
    mark: 'https://st-takla.org/Saints/Saint-Marc-the-Apostle/St-Mark-the-Evangelist-00-index.html',
    praiseAll: 'https://st-takla.org/Lyrics-Spiritual-Songs/Orthodox-Coptic-Lyrics-Praise-Glory-index-01.html',
    epsal: 'https://st-takla.org/Lyrics-Spiritual-Songs/Words-of-Coptic-Alhan-Tasbeha-Kodas/Arabic-Coptic-04-Epsalmodia-Tasbeha/Arab-Copts-Tasbeha-Ebsalmodya-Book-000-index.html',
    khol: 'https://st-takla.org/Lyrics-Spiritual-Songs/Words-of-Coptic-Alhan-Tasbeha-Kodas/Arabic-Coptic-Liturgy-Lyrics/Arab-Copts-Mass-Book-000-index.html',
    deacon: 'https://st-takla.org/Lyrics-Spiritual-Songs/Words-of-Coptic-Alhan-Tasbeha-Kodas/Arabic-Coptic-02-Deacons-Service/ArabicDeaconService-00-index.html',
    epsalia: 'https://st-takla.org/Lyrics-Spiritual-Songs/Words-of-Coptic-Alhan-Tasbeha-Kodas/Arabic-Coptic-05-Epsal-Epsalias/Epsalia-000-index-01.html',
    lyrics: 'https://st-takla.org/Lyrics-Spiritual-Songs/Spiritual_Songs_Lyrics_000-Index_.html',
    hymnAudio: 'https://st-takla.org/Multimedia/002-Hymns-index.html',
    tasbehaAudio: 'https://st-takla.org/Multimedia/005-Praise-index.html',
    masses: 'https://st-takla.org/Multimedia/003-Masses-index.html',
    carols: 'https://st-takla.org/Multimedia/001-Carols-index.html',
    church: 'https://www.stmarkos.org/index.php/ar',
    verseDay: 'https://www.stmarkos.org/index.php/ar/2014-03-03-23-21-19/2015-01-22-12-02-19',
    reflections: 'https://www.stmarkos.org/index.php/ar/2014-03-03-23-21-19/2015-03-02-22-38-10',
    bookMonth: 'https://www.stmarkos.org/index.php/ar/2013-12-28-16-52-18/bookofthemonth-ar',
    stories: 'https://www.stmarkos.org/index.php/ar/2013-12-28-16-52-18/2013-12-28-19-11-38',
    sunday: 'https://www.stmarkos.org/index.php/ar/2013-12-28-16-54-50/2013-12-28-19-46-16'
  };

  const HOURS = [
    { id: 'h0', at: 0, time: '12:00', ap: 'ص', f: 'نصف الليل' },
    { id: 'h1', at: 6, time: '6:00', ap: 'ص', f: 'الأولى' },
    { id: 'h3', at: 9, time: '9:00', ap: 'ص', f: 'الثالثة' },
    { id: 'h6', at: 12, time: '12:00', ap: 'م', f: 'السادسة' },
    { id: 'h9', at: 15, time: '3:00', ap: 'م', f: 'التاسعة' },
    { id: 'h11', at: 17, time: '5:00', ap: 'م', f: 'الحادية عشرة' },
    { id: 'h12', at: 21, time: '9:00', ap: 'م', f: 'النوم' }
  ];
  const HOUR_ORDER = ['h1', 'h3', 'h6', 'h9', 'h11', 'h12', 'h0'];

  const VOTD = [[43,3,16],[19,23,1],[50,4,13],[23,41,10],[40,11,28],[20,3,5],[45,8,28],[6,1,9],[19,46,1],[24,29,11],[19,119,105],[46,13,4],[40,6,33],[43,14,6],[19,27,1],[23,40,31],[45,12,2],[50,4,6],[58,11,1],[19,121,1],[48,2,20],[43,15,5],[47,12,9],[40,5,16],[62,4,19],[19,34,8],[25,3,22],[33,6,8],[51,3,23],[59,1,5],[19,37,4],[60,5,7],[19,91,1],[45,5,8],[49,2,8],[40,28,20],[43,8,12],[19,139,14],[23,26,3],[66,21,4]];

  /* ---------- أدوات ---------- */
  function h(tag, props, ...kids) {
    const e = document.createElement(tag);
    for (const [k, v] of Object.entries(props || {})) {
      if (k === 'class') e.className = v;
      else if (k === 'text') e.textContent = v;
      else if (k.startsWith('on')) e.addEventListener(k.slice(2), v);
      else if (v !== false && v != null) e.setAttribute(k, v);
    }
    for (const kid of kids.flat()) {
      if (kid == null || kid === false) continue;
      e.append(kid.nodeType ? kid : document.createTextNode(kid));
    }
    return e;
  }
  function icon(name, size = 22) {
    const sp = document.createElement('span');
    sp.style.display = 'inline-grid';
    sp.innerHTML = `<svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${ICONS[name] || ''}</svg>`;
    return sp;
  }
  const norm = str => (str || '').replace(/[\u064B-\u065F\u0670\u0640]/g, '').replace(/[أإآٱ]/g, 'ا').replace(/ى/g, 'ي').replace(/ة/g, 'ه').toLowerCase();
  const api = async url => {
    const r = await fetch(url);
    if (!r.ok) throw new Error(String(r.status));
    return r.json();
  };
  const isInternal = u => { try { return INTERNAL.includes(new URL(u).hostname); } catch { return false; } };
  const readHref = (u, f) => '#/read?u=' + encodeURIComponent(u) + (f ? '&f=' + encodeURIComponent(f) : '');
  const loadingBox = () => h('div', { class: 'loading' }, h('span', { class: 'spin' }), s('loading'));
  const fmtNum = n => n.toLocaleString(lang === 'ar' ? 'ar-EG' : 'en');
  const getFs = () => parseFloat(localStorage.getItem('ra.fs') || '1');
  const setFs = v => { v = Math.min(1.7, Math.max(.8, v)); localStorage.setItem('ra.fs', String(v)); document.documentElement.style.setProperty('--fs', v); };
  const lsGet = (k, d) => { try { return JSON.parse(localStorage.getItem(k)) ?? d; } catch { return d; } };
  const lsSet = (k, v) => { try { localStorage.setItem(k, JSON.stringify(v)); } catch {} };

  function errorBox(msg, retry) {
    return h('div', { class: 'empty' },
      h('p', { text: msg }),
      retry && h('button', { class: 'btn sm', type: 'button', onclick: retry, text: s('retry') }));
  }

  function pageHead(title, sub, extra) {
    return h('div', { class: 'page-head' }, h('div', {}, h('h2', { text: title }), sub && h('p', { text: sub })), extra);
  }
  function linkCard(title, desc, href) {
    return h('a', { class: 'link-card', href }, h('b', { text: title }), desc && h('span', { text: desc }));
  }

  /* ---------- التاريخ القبطي ---------- */
  function jdn(y, m, d) {
    const a = Math.floor((14 - m) / 12), yy = y + 4800 - a, mm = m + 12 * a - 3;
    return d + Math.floor((153 * mm + 2) / 5) + 365 * yy + Math.floor(yy / 4) - Math.floor(yy / 100) + Math.floor(yy / 400) - 32045;
  }
  function coptic(date) {
    const c = jdn(date.getFullYear(), date.getMonth() + 1, date.getDate()) - 1825030;
    const year = Math.floor((4 * c + 1463) / 1461);
    const doy = c - (365 * (year - 1) + Math.floor(year / 4));
    return { year, month: Math.floor(doy / 30) + 1, day: doy % 30 + 1 };
  }
  window.__coptic = coptic; // للاختبار
  const copticText = c => `${fmtNum(c.day)} ${MONTHS[lang === 'ar' ? 'ar' : 'en'][c.month - 1]} ${fmtNum(c.year)}`;

  /* ---------- الأجبية: الساعة الحالية ---------- */
  function currentHour(now = new Date()) {
    const mins = now.getHours() * 60 + now.getMinutes();
    let cur = HOURS[0];
    for (const hr of HOURS) if (hr.at * 60 <= mins) cur = hr;
    const idx = HOUR_ORDER.indexOf(cur.id);
    const next = HOURS.find(x => x.id === HOUR_ORDER[(idx + 1) % HOUR_ORDER.length]);
    return { cur, next };
  }
  const openHour = hr => { location.hash = readHref(URLS.agpeya, hr.f); };

  /* ---------- التنقل ---------- */
  const VIEWS = ['home', 'chat', 'bible', 'agpeya', 'saints', 'praise', 'hymns', 'library', 'church', 'read'];
  const TITLES = { home: 'navHome', chat: 'navChat', bible: 'navBible', agpeya: 'navAgpeya', saints: 'navSaints', praise: 'navPraise', hymns: 'navHymns', library: 'navLibrary', church: 'navChurch', read: null };
  let current = 'home', lastParams = null;

  function parseHash() {
    const raw = location.hash.replace(/^#\/?/, '');
    const [path, qs] = raw.split('?');
    const parts = path.split('/').filter(Boolean);
    return { name: VIEWS.includes(parts[0]) ? parts[0] : 'home', parts: parts.slice(1), q: new URLSearchParams(qs || '') };
  }
  function go(name) { if (current !== name || location.hash !== '#/' + name) location.hash = '#/' + name; }

  function show(name) {
    current = name;
    document.body.dataset.view = name;
    document.querySelectorAll('[data-view]').forEach(v => { if (v.tagName !== 'BODY') v.classList.toggle('hidden', v.dataset.view !== name); });
    document.querySelector('.composer').classList.toggle('hidden', name !== 'chat');
    document.querySelectorAll('[data-nav]').forEach(a => a.classList.toggle('on', a.dataset.nav === name));
    const tk = TITLES[name];
    q('#pageTitle').textContent = tk ? t(tk) : '';
    document.title = (tk ? t(tk) + ' — ' : '') + t('appName');
    closeDrawer();
  }

  const RENDER = { home: renderHome, bible: renderBible, agpeya: renderAgpeya, saints: renderSaints, praise: renderPraise, hymns: renderHymns, library: renderLibrary, church: renderChurch, read: renderRead };
  function route() {
    const p = parseHash();
    lastParams = p;
    hideVerseBar();
    show(p.name);
    if (RENDER[p.name]) RENDER[p.name](p);
    if (p.name === 'chat') { if (typeof stick === 'function') stick(); }
    else if (!(p.name === 'bible' && p.q.get('v'))) q('#scroll').scrollTop = 0;
  }

  /* ---------- الرئيسية ---------- */
  function renderHome() {
    const body = q('#homeBody'); body.innerHTML = '';
    const now = new Date();
    const dateStr = now.toLocaleDateString(lang === 'ar' ? 'ar-EG' : 'en-GB', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
    const cop = coptic(now);

    const input = h('input', { type: 'text', placeholder: s('askPh'), maxlength: '300', 'aria-label': s('askBtn') });
    const ask = () => { const v = input.value.trim(); if (v) window.askAI(v); else go('chat'); };
    input.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); ask(); } });

    const hero = h('section', { class: 'hero' },
      h('svg-mark', {}),
      h('span', { class: 'kicker' }, icon('church', 18), s('kicker')),
      h('h1', { text: t('appName') }),
      h('p', { text: s('heroSub') }),
      h('div', { class: 'ask' }, input, h('button', { type: 'button', onclick: ask, text: s('askBtn') })),
      h('div', { class: 'chips' },
        h('span', { class: 'chip' }, dateStr),
        h('span', { class: 'chip' }, s('copticDate') + ': ', h('b', { text: copticText(cop) }))));
    hero.querySelector('svg-mark').outerHTML = '<svg class="hero-mark" viewBox="0 0 100 100" fill="none" stroke="#fff" stroke-width="1.2" aria-hidden="true"><circle cx="50" cy="50" r="46"/><circle cx="50" cy="50" r="38" stroke-opacity=".6"/><path d="M50 18v64M18 50h64" stroke-width="7" stroke-linecap="round"/><path d="M50 18l-5 6h10zM50 82l-5-6h10zM18 50l6-5v10zM82 50l-6-5v10z" fill="#fff" stroke="none"/></svg>';
    body.append(hero);

    // الآن
    const { cur, next } = currentHour(now);
    const hourCard = h('div', { class: 'now-card' },
      h('small', { text: s('prayerNow') }),
      h('strong', { text: s(cur.id) }),
      h('span', { class: 'muted', text: s(cur.id + 'd') }),
      h('span', { class: 'muted', style: 'font-size:.85rem' }, s('prayerNext') + ': ' + s(next.id)),
      h('button', { class: 'link', type: 'button', onclick: () => openHour(cur), text: s('openPrayer') + ' ←' }));

    const verseText = h('p', { class: 'verse-text', text: '…' });
    const verseRef = h('span', { class: 'verse-ref' });
    const verseCard = h('div', { class: 'now-card' }, h('small', { text: s('votd') }), verseText, verseRef,
      h('a', { class: 'link', href: '#/bible', text: s('openBible') + ' ←' }));
    loadVerseOfDay(now, verseText, verseRef);

    const synCard = h('div', { class: 'now-card' },
      h('small', { text: s('synaxToday') }),
      h('strong', { text: copticText(cop) }),
      h('span', { class: 'muted', text: s('saintsSub') }),
      h('button', { class: 'link', type: 'button', onclick: ev => openSynaxarium(cop.month, cop.day, ev.currentTarget), text: s('synaxOpen') + ' ←' }));

    body.append(h('div', { class: 'section-title' }, h('h2', { text: s('nowTitle') })), h('div', { class: 'now-grid' }, hourCard, verseCard, synCard));

    // الخدمات
    const tiles = [
      ['chat', '#/chat', 'feature'], ['bible', '#/bible'], ['agpeya', '#/agpeya'], ['saints', '#/saints'],
      ['praise', '#/praise'], ['hymns', '#/hymns'], ['library', '#/library', null, 'church'], ['read', readHref(URLS.readings), null, 'calendar'], ['church', '#/church']
    ];
    const grid = h('div', { class: 'tiles' });
    for (const [id, href, cls, iconName] of tiles) {
      grid.append(h('a', { class: 'tile ' + (cls || ''), href },
        h('span', { class: 'ico' }, icon(iconName || id, 26)),
        h('h3', { text: s('t_' + id) }), h('p', { text: s('d_' + id) })));
    }
    // أيقونة القراءات اليومية (تقويم)
    body.append(h('div', { class: 'section-title' }, h('h2', { text: s('services') }), h('span', { text: s('servicesSub') })), grid,
      h('p', { class: 'verse-foot', text: '✝ ' + s('footVerse') }));
  }

  async function loadVerseOfDay(now, textEl, refEl) {
    const start = new Date(now.getFullYear(), 0, 0);
    const day = Math.floor((now - start) / 86400000);
    const [b, c, v] = VOTD[day % VOTD.length];
    try {
      const d = await api(`/api/bible/chapter?b=${b}&c=${c}`);
      if (!d.ready || !d.verses) throw new Error('x');
      textEl.textContent = '«' + d.verses[v - 1] + '»';
      refEl.textContent = `${d.ar} ${fmtNum(c)}:${fmtNum(v)}`;
    } catch {
      textEl.textContent = '«' + s('footVerse') + '»';
      refEl.textContent = 'مزمور ٢٣: ١';
    }
  }

  async function openSynaxarium(month, day, btn) {
    if (btn) btn.disabled = true;
    try {
      const d = await api(`/api/synaxarium?month=${month}&day=${day}`);
      location.hash = readHref(d.url);
    } catch {
      location.hash = '#/saints';
    } finally { if (btn) btn.disabled = false; }
  }

  /* ---------- الكتاب المقدس ---------- */
  const bible = { books: null, testament: lsGet('ra.testament', 'ot') };
  const sel = new Set();

  async function ensureBooks(body, retry) {
    if (bible.books) return true;
    body.innerHTML = ''; body.append(loadingBox());
    let d = null;
    try { d = await api('/api/bible/books'); } catch {}
    if (!d || !d.ready) {
      body.innerHTML = ''; body.append(pageHead(t('navBible')), errorBox((d && d.error) || s('bibleFail'), retry));
      return false;
    }
    bible.books = d.books;
    return true;
  }

  async function renderBible(p) {
    const body = q('#bibleBody');
    if (!(await ensureBooks(body, () => renderBible(p)))) return;
    const b = parseInt(p.parts[0], 10), c = parseInt(p.parts[1], 10);
    if (b >= 1 && b <= 66 && c >= 1) return drawChapter(body, b, c, parseInt(p.q.get('v'), 10) || 0);
    if (b >= 1 && b <= 66) return drawChapters(body, b);
    drawBooks(body);
  }

  function drawBooks(body) {
    body.innerHTML = '';
    body.append(pageHead(t('navBible'), s('bibleSub')));

    const results = h('div', { id: 'bibleResults' });
    const field = h('input', { class: 'field', type: 'search', placeholder: s('bibleSearchPh'), maxlength: '60' });
    const doSearch = async () => {
      const v = field.value.trim();
      if (v.length < 2) { results.innerHTML = ''; grid.classList.remove('hidden'); return; }
      grid.classList.add('hidden'); results.innerHTML = ''; results.append(loadingBox());
      try {
        const d = await api('/api/bible/search?q=' + encodeURIComponent(v));
        results.innerHTML = '';
        if (!d.hits.length) { results.append(h('div', { class: 'empty', text: s('noResults') })); return; }
        results.append(h('p', { class: 'muted', text: `${fmtNum(d.total)} ${s('results')}` }));
        const toks = norm(v).split(' ').filter(Boolean);
        for (const hit of d.hits) {
          const row = h('button', { class: 'hit', type: 'button', onclick: () => { location.hash = `#/bible/${hit.b}/${hit.c}?v=${hit.v}`; } },
            h('b', { text: `${hit.ar} ${fmtNum(hit.c)}:${fmtNum(hit.v)}` }));
          row.append(markText(hit.text, toks));
          results.append(row);
        }
      } catch { results.innerHTML = ''; results.append(errorBox(s('bibleFail'), doSearch)); }
    };
    field.addEventListener('keydown', e => { if (e.key === 'Enter') { e.preventDefault(); doSearch(); } });
    field.addEventListener('input', () => { if (!field.value.trim()) doSearch(); });

    const seg = h('div', { class: 'seg' },
      ['ot', 'nt'].map(k => h('button', { type: 'button', class: bible.testament === k ? 'on' : '', text: s(k),
        onclick: () => { bible.testament = k; lsSet('ra.testament', k); drawBooks(body); } })));
    body.append(h('div', { class: 'bible-tools' }, seg, field, h('button', { class: 'btn', type: 'button', onclick: doSearch, text: s('search') })));

    const last = lsGet('ra.last', null);
    if (last && bible.books[last.b - 1]) {
      body.append(h('a', { class: 'link-card', href: `#/bible/${last.b}/${last.c}`, style: 'margin-bottom:18px' },
        h('span', { text: s('cont') }), h('b', { text: `${bible.books[last.b - 1].ar} ${fmtNum(last.c)}` })));
    }

    const grid = h('div', { class: 'books' });
    bible.books.filter(x => (bible.testament === 'ot') === x.ot).forEach(x =>
      grid.append(h('button', { class: 'book-btn', type: 'button', onclick: () => { location.hash = `#/bible/${x.n}`; }, text: x.ar })));
    body.append(grid, results, h('p', { class: 'muted', style: 'margin-top:22px;font-size:.88rem', text: s('bibleNote') }));
  }

  function markText(text, toks) {
    const span = h('span');
    const nt = text; let out = '';
    // تظليل بسيط: نبحث على النص المطبّع حرفًا بحرف (التطبيع لا يغيّر الطول إلا بإزالة التشكيل)
    const marks = [];
    const plain = [...nt]; const map = []; let n = '';
    plain.forEach((ch, i) => { const nc = norm(ch); if (nc) { for (const k of nc) { n += k; map.push(i); } } });
    for (const tk of toks) { let pos = 0; while ((pos = n.indexOf(tk, pos)) >= 0) { marks.push([map[pos], map[pos + tk.length - 1] + 1]); pos += tk.length; } }
    marks.sort((a, b) => a[0] - b[0]);
    let cursor = 0;
    for (const [a, b] of marks) {
      if (a < cursor) continue;
      span.append(plain.slice(cursor, a).join(''));
      span.append(h('mark', { text: plain.slice(a, b).join('') }));
      cursor = b;
    }
    span.append(plain.slice(cursor).join(''));
    return span;
  }

  function bibleCrumbs(b, c) {
    const bk = bible.books[b - 1];
    const bar = h('div', { class: 'crumbs' }, h('a', { href: '#/bible', text: t('navBible') }));
    bar.append(' › ', c ? h('a', { href: `#/bible/${b}`, text: bk.ar }) : bk.ar);
    if (c) bar.append(' › ', `${s('chapter')} ${fmtNum(c)}`);
    return bar;
  }

  function drawChapters(body, b) {
    const bk = bible.books[b - 1];
    body.innerHTML = '';
    body.append(bibleCrumbs(b), pageHead(bk.ar, `${fmtNum(bk.chapters)} ${s('chapters')}`));
    const grid = h('div', { class: 'chapters' });
    for (let i = 1; i <= bk.chapters; i++)
      grid.append(h('a', { class: 'chap-btn', href: `#/bible/${b}/${i}`, style: 'display:grid;place-items:center;text-decoration:none;color:inherit', text: fmtNum(i) }));
    body.append(grid);
  }

  async function drawChapter(body, b, c, focusVerse) {
    const bk = bible.books[b - 1];
    body.innerHTML = ''; body.append(bibleCrumbs(b, c), loadingBox());
    let d;
    try { d = await api(`/api/bible/chapter?b=${b}&c=${c}`); if (!d.verses) throw 0; }
    catch { body.innerHTML = ''; body.append(bibleCrumbs(b), errorBox(s('bibleFail'), () => drawChapter(body, b, c, focusVerse))); return; }
    lsSet('ra.last', { b, c });
    sel.clear();

    const hlSet = new Set(lsGet('ra.hl', []));
    const key = v => `${b}:${c}:${v}`;

    const prev = c > 1 ? [b, c - 1] : (b > 1 ? [b - 1, bible.books[b - 2].chapters] : null);
    const nextC = c < bk.chapters ? [b, c + 1] : (b < 66 ? [b + 1, 1] : null);
    const navBtn = (target, label) => target
      ? h('a', { class: 'btn alt sm', href: `#/bible/${target[0]}/${target[1]}`, text: label })
      : h('span');

    const verses = h('div', { class: 'verses' });
    d.verses.forEach((txt, i) => {
      const n = i + 1;
      const el = h('span', { class: 'verse' + (hlSet.has(key(n)) ? ' hl' : ''), 'data-v': String(n) }, h('sup', { text: fmtNum(n) }), txt);
      el.addEventListener('click', () => {
        if (sel.has(n)) { sel.delete(n); el.classList.remove('sel'); } else { sel.add(n); el.classList.add('sel'); }
        updateVerseBar(b, c, d, hlSet, verses);
      });
      verses.append(el);
    });

    const fsBar = h('div', { class: 'grp' },
      h('button', { class: 'btn alt sm', type: 'button', onclick: () => setFs(getFs() - .1), 'aria-label': s('fontMinus'), text: 'أ−' }),
      h('button', { class: 'btn alt sm', type: 'button', onclick: () => setFs(getFs() + .1), 'aria-label': s('fontPlus'), text: 'أ+' }),
      h('button', { class: 'btn sm', type: 'button', text: s('explain'),
        onclick: () => window.askAI(`اشرح لي أصحاح ${bk.ar} ${c} بشكل مبسط ومختصر حسب تعليم الكنيسة القبطية الأرثوذكسية.`) }));

    body.innerHTML = '';
    body.append(
      bibleCrumbs(b, c),
      h('div', { class: 'reader-bar' }, navBtn(prev, '→ ' + s('prev')), fsBar, navBtn(nextC, s('next') + ' ←')),
      h('article', { class: 'scripture' },
        h('h3', { class: 'ch-title' }, h('small', { text: bk.ar }), `${s('chapter')} ${fmtNum(c)}`), verses),
      h('div', { class: 'reader-bar' }, navBtn(prev, '→ ' + s('prev')), h('span'), navBtn(nextC, s('next') + ' ←')));

    if (focusVerse) {
      const el = verses.querySelector(`[data-v="${focusVerse}"]`);
      if (el) { el.scrollIntoView({ block: 'center' }); el.classList.add('flash'); }
    }
  }

  function updateVerseBar(b, c, d, hlSet, verses) {
    const bar = q('#verseBar');
    if (!sel.size) { hideVerseBar(); return; }
    const list = [...sel].sort((x, y) => x - y);
    const ref = `${bible.books[b - 1].ar} ${c}:${rangeText(list)}`;
    const text = list.map(v => d.verses[v - 1]).join(' ');
    bar.innerHTML = '';
    bar.append(
      h('button', { type: 'button', text: s('copy'), onclick: async ev => {
        try { await navigator.clipboard.writeText(`${text}\n— ${ref}`); ev.currentTarget.textContent = s('copied'); } catch {}
        setTimeout(clearSel, 700); } }),
      h('button', { type: 'button', text: s('hl'), onclick: () => {
        const allHl = list.every(v => hlSet.has(`${b}:${c}:${v}`));
        list.forEach(v => { const k = `${b}:${c}:${v}`; if (allHl) hlSet.delete(k); else hlSet.add(k); verses.querySelector(`[data-v="${v}"]`)?.classList.toggle('hl', !allHl); });
        lsSet('ra.hl', [...hlSet]); clearSel(); } }),
      h('button', { type: 'button', text: s('ask'), onclick: () => {
        window.askAI(`اشرح لي هذه الآيات (${ref}) بإيجاز حسب تعليم الكنيسة القبطية الأرثوذكسية: «${text.slice(0, 1500)}»`); } }));
    bar.classList.remove('hidden');
  }
  function rangeText(list) { return list.length === 1 ? String(list[0]) : `${list[0]}-${list[list.length - 1]}`; }
  function clearSel() { sel.clear(); document.querySelectorAll('.verse.sel').forEach(e => e.classList.remove('sel')); hideVerseBar(); }
  function hideVerseBar() { q('#verseBar').classList.add('hidden'); sel.clear(); }

  /* ---------- الأجبية ---------- */
  function renderAgpeya() {
    const body = q('#agpeyaBody'); body.innerHTML = '';
    body.append(pageHead(t('navAgpeya'), s('agpeyaSub')));
    const { cur } = currentHour();
    const list = h('div', { class: 'hours' });
    HOUR_ORDER.map(id => HOURS.find(x => x.id === id)).forEach(hr => {
      list.append(h('div', { class: 'hour' + (hr.id === cur.id ? ' now' : '') },
        h('div', { class: 'time' }, hr.time, h('small', { text: hr.ap === 'ص' ? (lang === 'ar' ? 'صباحًا' : 'AM') : (lang === 'ar' ? 'م / مساءً' : 'PM') })),
        h('div', {}, h('h3', {}, s(hr.id), hr.id === cur.id && h('span', { class: 'badge', text: s('now') })), h('p', { text: s(hr.id + 'd') })),
        h('button', { class: 'btn' + (hr.id === cur.id ? ' gold' : ' alt'), type: 'button', onclick: () => openHour(hr), text: s('open') })));
    });
    body.append(list,
      h('div', { class: 'section-title' }, h('h2', { text: s('services') })),
      h('div', { class: 'link-grid' },
        linkCard(s('fullAgpeya'), s('fullAgpeyaD'), readHref(URLS.agpeya)),
        linkCard(s('psalms'), s('psalmsD'), '#/bible/19'),
        linkCard(s('audioAgpeya'), s('audioD'), readHref(URLS.agpeyaAudio)),
        linkCard(s('prayers'), s('prayersD'), readHref(URLS.prayers))));
  }

  /* ---------- سير القديسين ---------- */
  function renderSaints() {
    const body = q('#saintsBody'); body.innerHTML = '';
    body.append(pageHead(t('navSaints'), s('saintsSub')));
    const cop = coptic(new Date());

    const todayBtn = h('button', { class: 'btn', type: 'button', text: s('readToday'), onclick: ev => openSynaxarium(cop.month, cop.day, ev.currentTarget) });
    body.append(h('div', { class: 'today-card' },
      h('small', { text: s('synaxToday') }), h('h3', { text: copticText(cop) }),
      h('div', { class: 'row' }, todayBtn)));

    body.append(h('div', { class: 'section-title' }, h('h2', { text: s('pickDay') })));
    const ms = h('select', { 'aria-label': s('month') });
    MONTHS[lang === 'ar' ? 'ar' : 'en'].forEach((m, i) => ms.append(h('option', { value: String(i + 1), text: m, selected: i + 1 === cop.month ? 'selected' : null })));
    const ds = h('select', { 'aria-label': s('day') });
    const fillDays = () => { const max = ms.value === '13' ? 6 : 30; const keep = Math.min(parseInt(ds.value || cop.day, 10), max); ds.innerHTML = ''; for (let i = 1; i <= max; i++) ds.append(h('option', { value: String(i), text: fmtNum(i), selected: i === keep ? 'selected' : null })); };
    fillDays(); ms.addEventListener('change', fillDays);
    body.append(h('div', { class: 'picker' }, ms, ds, h('button', { class: 'btn alt', type: 'button', text: s('go'), onclick: ev => openSynaxarium(parseInt(ms.value, 10), parseInt(ds.value, 10), ev.currentTarget) })));

    body.append(h('div', { class: 'section-title' }, h('h2', { text: s('monthsT') })));
    const slugs = ['01-Tout', '02-Baba', '03-Hatour', '04-Keiahk', '05-Toba', '06-Amshir', '07-Bramhat', '08-Bermouda', '09-Bachans', '10-Baounah', '11-Abib', '12-Mesra', '13-Nasiea'];
    const months = h('div', { class: 'months' });
    slugs.forEach((sl, i) => months.append(h('a', { class: 'chip', style: 'justify-content:center;padding:10px', href: readHref(`https://st-takla.org/Full-Free-Coptic-Books/Synaxarium-or-Synaxarion/El-Seneksar-or-Sanaksar-${sl}.html`), text: MONTHS[lang === 'ar' ? 'ar' : 'en'][i] })));
    body.append(months);

    body.append(h('div', { class: 'section-title' }, h('h2', { text: s('moreSaints') })),
      h('div', { class: 'link-grid' },
        linkCard(s('dict'), s('dictD'), readHref(URLS.saintsDict)),
        linkCard(s('popes'), s('popesD'), readHref(URLS.popes)),
        linkCard(s('markT'), s('markD'), readHref(URLS.mark)),
        linkCard(s('bishops'), '', readHref(URLS.bishops)),
        linkCard(s('monks'), '', readHref(URLS.monks)),
        linkCard(s('chars'), s('charsD'), readHref(URLS.chars))));
  }

  /* ---------- المدائح ---------- */
  let praiseTimer = 0;
  function renderPraise() {
    const body = q('#praiseBody'); body.innerHTML = '';
    body.append(pageHead(t('navPraise'), s('praiseSub'), h('a', { class: 'btn alt sm', href: readHref(URLS.praiseAll), text: s('allPraise') })));

    const field = h('input', { class: 'field', type: 'search', placeholder: s('praisePh'), maxlength: '60' });
    const info = h('p', { class: 'muted' });
    const out = h('div');
    const chips = h('div', { class: 'chips', style: 'margin:0 0 16px' });
    const quick = lang === 'ar'
      ? ['العذراء', 'الملاك ميخائيل', 'مارجرجس', 'الأنبا أنطونيوس', 'الأنبا بولا', 'مارمرقس', 'الأنبا موسى', 'البابا كيرلس', 'الشهيد', 'القديسة']
      : ['العذراء', 'ميخائيل', 'مارجرجس', 'أنطونيوس', 'بولا', 'مارمرقس', 'موسى', 'كيرلس', 'الشهيد', 'القديسة'];
    quick.forEach(w => chips.append(h('button', { class: 'chip', type: 'button', text: w, onclick: () => { field.value = w; run(); } })));

    const run = async () => {
      out.innerHTML = ''; out.append(loadingBox()); info.textContent = '';
      try {
        const d = await api('/api/praises?q=' + encodeURIComponent(field.value.trim()));
        out.innerHTML = '';
        if (!d.total) { out.append(errorBox(s('praiseEmpty'), run)); return; }
        info.textContent = `${fmtNum(d.items.length)} / ${fmtNum(d.total)} ${s('praiseCount')}`;
        if (!d.items.length) { out.append(h('div', { class: 'empty', text: s('noResults') })); return; }
        const grid = h('div', { class: 'link-grid' });
        d.items.forEach(it => grid.append(linkCard(it.title, '', readHref(it.url))));
        out.append(grid);
      } catch { out.innerHTML = ''; out.append(errorBox(s('praiseEmpty'), run)); }
    };
    field.addEventListener('input', () => { clearTimeout(praiseTimer); praiseTimer = setTimeout(run, 350); });
    body.append(field, h('div', { style: 'height:12px' }), chips, info, out);
    run();
  }

  /* ---------- الألحان ---------- */
  function hymnHref(section, path, from) {
    const query = new URLSearchParams();
    if (path) query.set('p', path);
    if (from) query.set('from', from);
    const queryString = query.toString();
    return `#/hymns/${section}${queryString ? '?' + queryString : ''}`;
  }

  async function renderHymns(route) {
    const body = q('#hymnsBody');
    const section = route.parts[0] === 'audio' ? 'audio' : 'text';
    const path = route.q.get('p');
    const from = route.q.get('from');
    body.innerHTML = '';
    body.append(pageHead(t('navHymns'), s('hymnsSub')));

    const tabs = h('div', { class: 'tabs' },
      h('a', { class: 'chip' + (section === 'text' ? ' on' : ''), href: hymnHref('text'), text: s('tabTexts') }),
      h('a', { class: 'chip' + (section === 'audio' ? ' on' : ''), href: hymnHref('audio'), text: s('tabAudio') }));
    const panel = h('div', { class: 'hymn-library' });
    body.append(tabs, panel);
    panel.append(loadingBox());

    try {
      const query = new URLSearchParams({ section });
      if (path) query.set('path', path);
      const page = await api('/api/hymns?' + query);
      panel.innerHTML = '';
      const heading = h('div', { class: 'content-toolbar' });
      if (path) heading.append(h('a', { class: 'btn alt sm', href: hymnHref(section, from), text: '← ' + s('back') }));
      heading.append(h('div', { class: 'content-heading' }, h('h3', { text: page.arabicTitle || page.title }), page.subtitle && h('p', { class: 'muted', text: page.subtitle })));
      panel.append(heading);

      if (page.items?.length) {
        const search = h('input', { class: 'field content-search', type: 'search', placeholder: s('hymnSearch'), 'aria-label': s('hymnSearch') });
        const grid = h('div', { class: 'content-card-grid' });
        const cards = [];
        for (const item of page.items) {
          const card = h('article', { class: 'content-card', 'data-search': norm(`${item.title} ${item.arabicTitle || ''}`) },
            h('small', { text: item.type === 'track' ? s('tabAudio') : (section === 'audio' ? s('tabAudio') : s('tabTexts')) }),
            h('h3', { text: item.arabicTitle ? `${item.arabicTitle} — ${item.title}` : item.title }),
            item.duration && h('p', { class: 'muted', text: item.duration }));
          if (item.type === 'track' && item.audioUrl) {
            try {
              const audioUrl = new URL(item.audioUrl);
              if (audioUrl.protocol === 'https:') card.append(h('audio', { controls: true, preload: 'none', src: audioUrl.href, 'aria-label': item.title }));
            } catch {}
          } else if (item.path) {
            card.append(h('a', { class: 'btn alt sm', href: hymnHref(section, item.path, path || null), text: s('hymnOpen') }));
          }
          cards.push(card);
          grid.append(card);
        }
        search.addEventListener('input', () => {
          const term = norm(search.value.trim());
          cards.forEach(card => { card.hidden = !card.dataset.search.includes(term); });
        });
        panel.append(search, grid);
      }

      if (page.lines?.length) {
        const lyrics = h('article', { class: 'hymn-lyrics' });
        if (page.copticTitle) lyrics.append(h('h3', { class: 'hymn-coptic-title', text: page.copticTitle }));
        for (const line of page.lines) {
          const row = h('div', { class: 'hymn-line' });
          if (line.coptic) row.append(h('p', { class: 'hymn-coptic', text: line.coptic }));
          if (line.arabic) row.append(h('p', { class: 'hymn-arabic', text: line.arabic }));
          if (line.transliteration) row.append(h('p', { class: 'muted', text: line.transliteration }));
          if (line.english) row.append(h('p', { class: 'muted', text: line.english }));
          lyrics.append(row);
        }
        panel.append(lyrics);
      }

      if (page.recordings?.length) {
        const sectionTitle = h('div', { class: 'section-title' }, h('h2', { text: s('hymnRecordings') }));
        const grid = h('div', { class: 'content-card-grid' });
        for (const recording of page.recordings) {
          const player = h('audio', { controls: true, preload: 'none', 'aria-label': recording.title });
          const status = h('span', { class: 'muted' });
          const button = h('button', { class: 'btn alt sm', type: 'button', text: s('hymnListen'), onclick: async () => {
            button.disabled = true;
            status.textContent = '';
            try {
              const query = new URLSearchParams({ path: page.path, id: String(recording.recordingId) });
              const result = await api('/api/hymns/recording?' + query);
              const audioUrl = new URL(result.url);
              if (audioUrl.protocol !== 'https:' || !['tasbeha.org', 'media.tasbeha.org'].includes(audioUrl.hostname)) throw new Error('Unsupported recording');
              player.src = audioUrl.href;
              await player.play();
            } catch { status.textContent = s('hymnPlayFail'); }
            finally { button.disabled = false; }
          } });
          grid.append(h('article', { class: 'content-card' }, h('small', { text: recording.arabicTitle || recording.artist || '' }), h('h3', { text: recording.title }), recording.duration && h('p', { class: 'muted', text: recording.duration }), button, player, status));
        }
        panel.append(sectionTitle, grid);
      }

      if (!page.items?.length && !page.lines?.length && !page.recordings?.length)
        panel.append(h('p', { class: 'empty', text: s('noContent') }));
    } catch {
      panel.innerHTML = '';
      panel.append(h('div', { class: 'empty' }, h('p', { text: s('contentFail') }), h('button', { class: 'btn sm', type: 'button', text: s('retry'), onclick: () => renderHymns(route) })));
    }
  }

  /* ---------- مكتبة المحتوى الكنسي ---------- */
  const CHURCH_SECTIONS = [
    { id: 'masses', title: 'serviceMasses', description: 'serviceMassesD' },
    { id: 'theology', title: 'serviceTheology', description: 'serviceTheologyD' },
    { id: 'bible-questions', title: 'serviceBibleQuestions', description: 'serviceBibleQuestionsD' },
    { id: 'rites', title: 'serviceRites', description: 'serviceRitesD' },
    { id: 'commentary', title: 'serviceCommentary', description: 'serviceCommentaryD' }
  ];
  const libraryHref = (service, path, from) => {
    const query = new URLSearchParams();
    if (path) query.set('p', path);
    if (from) query.set('from', from);
    const queryString = query.toString();
    return `#/library/${service || ''}${queryString ? '?' + queryString : ''}`;
  };

  async function renderLibrary(route) {
    const body = q('#libraryBody');
    const service = route.parts[0] || '';
    const path = route.q.get('p');
    const from = route.q.get('from');
    body.innerHTML = '';
    body.append(pageHead(t('navLibrary'), s('librarySub')));

    if (!service) {
      body.append(h('p', { class: 'muted library-intro', text: s('libraryHome') }));
      const grid = h('div', { class: 'content-card-grid' });
      CHURCH_SECTIONS.forEach(section => grid.append(h('a', { class: 'content-card content-card-link', href: libraryHref(section.id) },
        h('span', { class: 'content-card-icon' }, icon(section.id === 'masses' ? 'calendar' : section.id === 'commentary' ? 'bible' : 'church', 24)),
        h('h3', { text: s(section.title) }), h('p', { class: 'muted', text: s(section.description) }))));
      body.append(grid);
      return;
    }

    if (service === 'commentary') {
      await renderCommentaryLibrary(body, path);
      return;
    }

    if (!CHURCH_SECTIONS.some(section => section.id === service)) {
      body.append(h('div', { class: 'empty', text: s('contentFail') }));
      return;
    }

    const panel = h('div', { class: 'church-library' });
    body.append(panel);
    panel.append(loadingBox());
    try {
      const query = new URLSearchParams();
      if (path) query.set('path', path);
      const page = await api(`/api/church-content/${encodeURIComponent(service)}?${query}`);
      panel.innerHTML = '';

      const toolbar = h('div', { class: 'content-toolbar' });
      const previousPath = from || '';
      toolbar.append(h('a', { class: 'btn alt sm', href: path ? libraryHref(service, previousPath) : libraryHref(''), text: '← ' + (path ? s('back') : s('contentBack')) }));
      if (!page.isIndex && page.title) toolbar.append(h('h2', { class: 'content-page-title', text: page.title }));
      panel.append(toolbar);

      const search = h('input', { class: 'field content-search', type: 'search', placeholder: s('contentSearch'), 'aria-label': s('contentSearch') });
      const items = page.items || [];
      const cards = [];
      if (items.length) {
        const grid = h('div', { class: 'content-card-grid' });
        for (const item of items) {
          const card = h('article', { class: 'content-card', 'data-search': norm(item.title) },
            h('small', { text: item.type === 'category' ? s('categoryLabel') : s('articleLabel') }),
            h('h3', { text: item.title }),
            item.metadata && h('p', { class: 'muted', text: item.metadata }),
            h('a', { class: 'btn alt sm', href: libraryHref(service, item.path, path), text: s('openContent') }));
          cards.push(card);
          grid.append(card);
        }
        search.addEventListener('input', () => {
          const term = norm(search.value.trim());
          cards.forEach(card => { card.hidden = !card.dataset.search.includes(term); });
        });
        toolbar.append(search);
        panel.append(grid);
      }

      if (!page.isIndex && page.contentHtml) {
        const article = h('article', { class: 'article church-article' });
        article.innerHTML = page.contentHtml;
        panel.append(article);
      }

      if (page.media?.length) {
        const mediaSection = h('section', { class: 'content-recordings' }, h('div', { class: 'section-title' }, h('h2', { text: s('hymnRecordings') })));
        const mediaGrid = h('div', { class: 'content-card-grid' });
        for (const item of page.media) {
          let source;
          try { source = new URL(item.url); } catch { continue; }
          const extension = source.pathname.toLowerCase().split('.').pop();
          const legacy = ['ra', 'ram', 'rm'].includes(extension);
          if (source.protocol === 'http:') source.protocol = 'https:';
          const playable = source.protocol === 'https:' && ['mp3', 'm4a', 'ogg', 'oga', 'wav'].includes(extension);
          const audio = h('audio', { controls: true, preload: 'none', 'aria-label': item.title });
          const status = h('p', { class: 'muted' });
          if (legacy && LegacyAudioSource(source.href)) {
            audio.src = '/api/church-content/audio?source=' + encodeURIComponent(source.href);
            audio.addEventListener('error', () => { status.textContent = s('legacyAudioFail'); });
          } else if (playable) audio.src = source.href;
          else continue;
          mediaGrid.append(h('article', { class: 'content-card' }, h('small', { text: s('audioLabel') }), h('h3', { text: item.title }), item.metadata && h('p', { class: 'muted', text: item.metadata }), audio, status));
        }
        mediaSection.append(mediaGrid);
        panel.append(mediaSection);
      }

      if (!items.length && (page.isIndex || !page.contentHtml) && !page.media?.length)
        panel.append(h('p', { class: 'empty', text: s('noContent') }));
      panel.append(h('p', { class: 'content-credit', text: s('sourceCredit') }));
      panel.onclick = event => {
        const link = event.target.closest('[data-church-path]');
        if (!link) return;
        event.preventDefault();
        location.hash = libraryHref(service, link.dataset.churchPath, path);
      };
    } catch {
      panel.innerHTML = '';
      panel.append(h('div', { class: 'empty' }, h('p', { text: s('contentFail') }), h('button', { class: 'btn sm', type: 'button', text: s('retry'), onclick: () => renderLibrary(route) })));
    }
  }

  function LegacyAudioSource(source) {
    try {
      const url = new URL(source);
      if (url.port || url.search || url.hash) return false;
      const path = url.pathname.toLowerCase();
      if (['stgeorgestjoseph.ca', 'www.stgeorgestjoseph.ca'].includes(url.hostname))
        return path.startsWith('/audio/stgeorgeliturgy/') && path.endsWith('.ra');
      if (['st-takla.org', 'www.st-takla.org'].includes(url.hostname))
        return path.startsWith('/multimedia/00-m3u/003-masses/') && path.endsWith('.ram');
      if (['islam-christianity.net', 'www.islam-christianity.net'].includes(url.hostname))
        return path.startsWith('/liturgies/') && ['.ram', '.rm'].some(extension => path.endsWith(extension));
      return false;
    } catch { return false; }
  }

  async function renderCommentaryLibrary(body, selectedId) {
    const panel = h('div', { class: 'church-library' });
    body.append(panel);
    panel.append(loadingBox());
    try {
      const data = await api('/api/bible-commentary');
      panel.innerHTML = '';
      panel.append(h('div', { class: 'content-toolbar' },
        h('a', { class: 'btn alt sm', href: libraryHref(''), text: '← ' + s('contentBack') }),
        h('h2', { class: 'content-page-title', text: data.title })));
      const books = data.books || [];
      const grid = h('div', { class: 'content-card-grid commentary-books' });
      for (const book of books) {
        grid.append(h('a', { class: 'content-card content-card-link' + (book.id === selectedId ? ' active' : ''), href: libraryHref('commentary', book.id) },
          h('small', { text: lang === 'ar' ? 'تفسير سفر' : 'Bible book commentary' }), h('h3', { text: book.title }), h('span', { class: 'btn alt sm', text: s('openContent') })));
      }
      panel.append(grid);
      if (selectedId && books.some(book => book.id === selectedId)) {
        const selected = books.find(book => book.id === selectedId);
        panel.append(h('div', { class: 'section-title' }, h('h2', { text: selected.title })));
        panel.append(h('iframe', { class: 'commentary-pdf', src: `/api/bible-commentary/${encodeURIComponent(selectedId)}`, title: selected.title, loading: 'lazy' }));
      }
      panel.append(h('p', { class: 'content-credit', text: s('commentaryCredit') }));
    } catch {
      panel.innerHTML = '';
      const retryQuery = new URLSearchParams();
      if (selectedId) retryQuery.set('p', selectedId);
      panel.append(h('div', { class: 'empty' }, h('p', { text: s('contentFail') }), h('button', { class: 'btn sm', type: 'button', text: s('retry'), onclick: () => renderLibrary({ parts: ['commentary'], q: retryQuery }) })));
    }
  }

  /* ---------- كنيستنا ---------- */
  function renderChurch() {
    const body = q('#churchBody'); body.innerHTML = '';
    body.append(pageHead(t('navChurch'), s('churchSub'), h('button', { class: 'btn sm', type: 'button', text: s('ask'), onclick: () => window.askAI('ما الخدمات والأنشطة التي تقدمها كنيسة مارمرقس مصر الجديدة؟') })));
    body.append(h('div', { class: 'link-grid' },
      linkCard(s('verseDay'), '', readHref(URLS.verseDay)),
      linkCard(s('reflections'), s('reflD'), readHref(URLS.reflections)),
      linkCard(s('bookMonth'), s('bookMonthD'), readHref(URLS.bookMonth)),
      linkCard(s('stories'), s('storiesD'), readHref(URLS.stories)),
      linkCard(s('sunday'), s('sundayD'), readHref(URLS.sunday)),
      linkCard(s('churchSite'), s('churchSiteD'), readHref(URLS.church))));
  }

  /* ---------- القارئ ---------- */
  function inline(parent, text) {
    parent.append(document.createTextNode(plainOf(text)));
  }
  const plainOf = text => text.replace(/\[([^\]]+)\]\((?:https?:[^\s)]+)\)/g, '$1');

  async function renderRead(p) {
    const body = q('#readBody');
    const u = p.q.get('u'); const f0 = p.q.get('f') || '';
    body.innerHTML = ''; body.append(loadingBox());
    if (!u || !isInternal(u)) { body.innerHTML = ''; body.append(errorBox(s('readFail'))); return; }
    let page;
    try { page = await api('/api/reader?u=' + encodeURIComponent(u)); }
    catch { body.innerHTML = ''; body.append(h('div', { class: 'read-head' }, h('button', { class: 'btn alt sm', type: 'button', onclick: () => history.back(), text: '→ ' + s('back') })), errorBox(s('readFail'), () => renderRead(p))); return; }

    let limit = 300, filter = f0;
    const article = h('article', { class: 'article reader-content' });
    const moreBtn = h('button', { class: 'btn alt more', type: 'button', text: s('more') });
    const draw = () => {
      article.innerHTML = '';
      const nf = norm(filter).trim();
      const blocks = nf ? page.blocks.filter(b => norm(plainOf(b.t)).includes(nf)) : page.blocks;
      if (!blocks.length) {
        article.append(h('div', { class: 'empty' }, h('p', { text: s('noMatch') }),
          h('button', { class: 'btn sm', type: 'button', text: s('clear'), onclick: () => { filter = ''; ff.value = ''; draw(); } })));
        moreBtn.classList.add('hidden'); return;
      }
      blocks.slice(0, limit).forEach(b => {
        const e = b.k === 'h' ? h('h3') : b.k === 'li' ? h('div', { class: 'li' }, h('span')) : h('p');
        inline(b.k === 'li' ? e.firstChild : e, b.t);
        article.append(e);
      });
      moreBtn.classList.toggle('hidden', blocks.length <= limit);
    };
    moreBtn.onclick = () => { limit += 300; draw(); };

    const ff = h('input', { class: 'field', type: 'search', placeholder: s('filter'), value: f0 });
    ff.addEventListener('input', () => { filter = ff.value; limit = 300; draw(); });

    const head = h('div', { class: 'read-head' },
      h('div', { class: 'read-tools' },
        h('button', { class: 'btn alt sm', type: 'button', onclick: () => { if (history.length > 1) history.back(); else go('home'); }, text: '→ ' + s('back') }),
        ff,
        h('button', { class: 'btn alt sm', type: 'button', onclick: () => setFs(getFs() - .1), 'aria-label': s('fontMinus'), text: 'أ−' }),
        h('button', { class: 'btn alt sm', type: 'button', onclick: () => setFs(getFs() + .1), 'aria-label': s('fontPlus'), text: 'أ+' }),
        h('button', { class: 'btn sm', type: 'button', text: s('askPage'), onclick: () => {
          const txt = page.blocks.map(b => plainOf(b.t)).join('\n').slice(0, 3500);
          window.askAI(`${s('explainPage')}: «${page.title}»\n\n${txt}`); } })),
      h('h2', { text: page.title }));

    body.innerHTML = '';
    body.append(head, article, moreBtn);
    draw();
    document.title = page.title + ' — ' + t('appName');
  }

  /* ---------- الأحداث العامة ---------- */
  window.Shell = {
    go,
    onLang() { if (lastParams) { show(current); if (RENDER[current]) RENDER[current](lastParams); } }
  };
  window.addEventListener('hashchange', route);
  setFs(getFs());
  route();
})();
