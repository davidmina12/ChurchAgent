'use strict';

/* ============ النصوص (عربي / English) ============ */
const T = {
  ar: {
    appName: 'الراعي',
    tagline: 'رفيقك الكنسي',
    menu: 'القائمة',
    navHome: 'الرئيسية', navChat: 'اسأل الراعي', navBible: 'الكتاب المقدس', navAgpeya: 'الأجبية',
    navSaints: 'سير القديسين', navPraise: 'مدائح القديسين', navHymns: 'الألحان', navLibrary: 'مكتبة الكنيسة', navChurch: 'كنيستنا',
    newChat: 'محادثة جديدة',
    history: 'المحادثات',
    theme: 'الوضع الليلي / النهاري',
    welcomeTitle: 'سلام ونعمة',
    welcomeText: 'اسأل الراعي عن الإيمان أو الكتاب المقدس أو الطقوس أو سير القديسين، وسأبحث لك في مكتبة الكنيسة.',
    placeholder: 'اكتب سؤالك هنا…',
    note: 'قد يخطئ المساعد. للأمور الروحية الشخصية استشر أب اعترافك.',
    searching: 'أبحث في المكتبة',
    thinking: 'لحظة…',
    sources: 'المصادر',
    copy: 'نسخ',
    copied: 'تم النسخ',
    del: 'حذف',
    noChats: 'لا توجد محادثات بعد.',
    pages: 'صفحة في المكتبة',
    libEmpty: 'المكتبة فاضية. افتح صفحة الإدارة لتجميع المواقع.',
    updating: 'جارٍ تحديث المكتبة…',
    err_nokey: 'مفتاح الـ API غير مضبوط. أضفه في User Secrets ثم أعد تشغيل المشروع.',
    err_auth: 'مفتاح API غير صحيح. راجع المفتاح في الإعدادات.',
    err_rate: 'الطلبات كتير دلوقتي. استنى شوية وجرّب تاني.',
    err_overloaded: 'الخدمة مشغولة حالياً. جرّب بعد لحظات.',
    err_network: 'تعذّر الاتصال بالخادم. تأكد إن المشروع شغال.',
    err_generic: 'حصلت مشكلة غير متوقعة. حاول مرة تانية.',
    voiceInput: 'التحدث بالميكروفون',
    voiceOutput: 'قراءة الردود صوتيًا',
    voiceListening: 'جارٍ الاستماع…',
    voiceUnsupported: 'الإدخال الصوتي غير مدعوم في هذا المتصفح.',
    suggestions: [
      'ما هو معنى الصوم الكبير وكيف تتدرج أسابيعه؟',
      'من هو القديس مارمرقس وماذا فعل في مصر؟',
      'اشرح لي معنى التناول في الكنيسة القبطية',
      'ما هي صلوات الأجبية السبع ومواعيدها؟'
    ]
  },
  en: {
    appName: 'Al-Raai',
    tagline: 'Your church companion',
    menu: 'Menu',
    navHome: 'Home', navChat: 'Ask the Shepherd', navBible: 'Holy Bible', navAgpeya: 'Agpeya',
    navSaints: 'Lives of Saints', navPraise: 'Saints\' Praises', navHymns: 'Hymns', navLibrary: 'Church Library', navChurch: 'Our Church',
    newChat: 'New chat',
    history: 'Chats',
    theme: 'Light / dark mode',
    welcomeTitle: 'Peace and grace',
    welcomeText: 'Ask Al-Raai about the faith, the Bible, the liturgy or the lives of the saints. I will search the church library for you.',
    placeholder: 'Type your question…',
    note: 'The assistant can make mistakes. For personal spiritual matters, speak with your father of confession.',
    searching: 'Searching the library',
    thinking: 'One moment…',
    sources: 'Sources',
    copy: 'Copy',
    copied: 'Copied',
    del: 'Delete',
    noChats: 'No chats yet.',
    pages: 'pages in the library',
    libEmpty: 'The library is empty. Open the admin page to collect websites.',
    updating: 'Updating the library…',
    err_nokey: 'The API key is not set. Add it in User Secrets and restart the project.',
    err_auth: 'The API key is invalid. Check the key in settings.',
    err_rate: 'Too many requests right now. Wait a moment and try again.',
    err_overloaded: 'The service is busy. Try again in a moment.',
    err_network: 'Could not reach the server. Make sure the project is running.',
    err_generic: 'Something went wrong. Please try again.',
    voiceInput: 'Speak with the microphone',
    voiceOutput: 'Read replies aloud',
    voiceListening: 'Listening…',
    voiceUnsupported: 'Voice input is not supported in this browser.',
    suggestions: [
      'What is the meaning of the Great Lent and how are its weeks arranged?',
      'Who was St. Mark and what did he do in Egypt?',
      'Explain the meaning of Communion in the Coptic Church',
      'What are the seven hours of the Agpeya and when are they prayed?'
    ]
  }
};

/* ============ الحالة ============ */
const $ = s => document.querySelector(s);
const root = document.documentElement;
const scroller = $('#scroll'), thread = $('#thread'), input = $('#input'), form = $('#form');

let lang = localStorage.getItem('ca.lang') || 'ar';
let chats = readJson('ca.chats', []);
let cur = null;
let busy = false, ctrl = null, pinned = true, libInfo = null;
let recognition = null, speaking = false, autoSpeak = localStorage.getItem('ca.autoSpeak') === '1';

function readJson(k, d) { try { return JSON.parse(localStorage.getItem(k)) ?? d; } catch { return d; } }
function persist() {
  try { localStorage.setItem('ca.chats', JSON.stringify(chats.slice(0, 60))); } catch {}
}
const t = k => T[lang][k];

/* ============ Markdown خفيف وآمن ============ */
function md(src) {
  const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  const inline = s => esc(s)
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
    .replace(/(^|[^*])\*([^*\n]+)\*/g, '$1<em>$2</em>')
    .replace(/\[([^\]]+)\]\((https?:\/\/[^\s)]+)\)/g, '$1');

  let html = '', list = null, para = [];
  const flushP = () => { if (para.length) { html += '<p>' + para.map(inline).join('<br>') + '</p>'; para = []; } };
  const closeList = () => { if (list) { html += `</${list}>`; list = null; } };

  for (const raw of src.replace(/\r/g, '').split('\n')) {
    const line = raw.trimEnd();
    let m;
    if (!line.trim()) { flushP(); closeList(); continue; }
    if ((m = line.match(/^(#{1,4})\s+(.*)$/))) {
      flushP(); closeList();
      const l = Math.min(m[1].length + 2, 5);
      html += `<h${l}>${inline(m[2])}</h${l}>`; continue;
    }
    if ((m = line.match(/^\s*[-*•]\s+(.*)$/))) {
      flushP(); if (list !== 'ul') { closeList(); html += '<ul>'; list = 'ul'; }
      html += `<li>${inline(m[1])}</li>`; continue;
    }
    if ((m = line.match(/^\s*\d+[.)]\s+(.*)$/))) {
      flushP(); if (list !== 'ol') { closeList(); html += '<ol>'; list = 'ol'; }
      html += `<li>${inline(m[1])}</li>`; continue;
    }
    if ((m = line.match(/^>\s?(.*)$/))) { flushP(); closeList(); html += `<blockquote>${inline(m[1])}</blockquote>`; continue; }
    closeList(); para.push(line);
  }
  flushP(); closeList();
  return html;
}

/* ============ اللغة والثيم ============ */
function applyLang() {
  root.lang = lang;
  root.dir = lang === 'ar' ? 'rtl' : 'ltr';
  document.title = t('appName');
  document.querySelectorAll('[data-i18n]').forEach(e => { e.textContent = t(e.dataset.i18n); });
  document.querySelectorAll('[data-i18n-ph]').forEach(e => { e.placeholder = t(e.dataset.i18nPh); });
  document.querySelectorAll('[data-i18n-title]').forEach(e => { e.title = t(e.dataset.i18nTitle); e.setAttribute('aria-label', t(e.dataset.i18nTitle)); });
  $('#langBtn').textContent = lang === 'ar' ? 'EN' : 'عربي';
  renderSuggestions(); renderDrawer(); renderLib();
  if (window.Shell) window.Shell.onLang();
}
function toggleLang() { lang = lang === 'ar' ? 'en' : 'ar'; localStorage.setItem('ca.lang', lang); applyLang(); }

function applyTheme(v) { root.dataset.theme = v; }
function toggleTheme() {
  const eff = root.dataset.theme === 'auto' ? (matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light') : root.dataset.theme;
  const next = eff === 'dark' ? 'light' : 'dark';
  localStorage.setItem('ca.theme', next); applyTheme(next);
}

/* ============ الواجهة ============ */
function renderSuggestions() {
  const box = $('#suggest'); box.innerHTML = '';
  t('suggestions').forEach(q => {
    const b = document.createElement('button'); b.type = 'button'; b.textContent = q;
    b.onclick = () => send(q); box.appendChild(b);
  });
}

function renderLib() {
  const el = $('#lib'); if (!libInfo) { el.textContent = ''; return; }
  const n = libInfo.pages.toLocaleString(lang === 'ar' ? 'ar-EG' : 'en');
  el.textContent = libInfo.pages > 0 ? `${n} ${t('pages')}` : t('libEmpty');
  if (libInfo.crawling) el.textContent += '\n' + t('updating');
}
function loadLib() {
  fetch('/api/status').then(r => r.json()).then(s => { libInfo = s; renderLib(); }).catch(() => {});
}

function renderDrawer() {
  const ul = $('#chatList'); ul.innerHTML = '';
  if (!chats.length) { const p = document.createElement('div'); p.className = 'chat-empty'; p.textContent = t('noChats'); ul.appendChild(p); return; }
  chats.forEach(c => {
    const li = document.createElement('li'); if (cur && cur.id === c.id) li.className = 'on';
    const open = document.createElement('button'); open.type = 'button'; open.className = 'open-chat'; open.textContent = c.title;
    open.onclick = () => { openChat(c.id); closeDrawer(); };
    const del = document.createElement('button'); del.type = 'button'; del.className = 'del'; del.title = t('del'); del.setAttribute('aria-label', t('del'));
    del.innerHTML = '<svg viewBox="0 0 24 24" width="17" height="17" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M6 6l12 12M18 6L6 18"/></svg>';
    del.onclick = () => { chats = chats.filter(x => x.id !== c.id); if (cur && cur.id === c.id) newChat(); persist(); renderDrawer(); };
    li.append(open, del); ul.appendChild(li);
  });
}

function openDrawer() { $('#drawer').classList.add('open'); $('#scrim').classList.add('show'); }
function closeDrawer() { $('#drawer').classList.remove('open'); $('#scrim').classList.remove('show'); }

function stick() { if (pinned) scroller.scrollTop = scroller.scrollHeight; }
scroller.addEventListener('scroll', () => { pinned = scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < 120; });

function setBusy(v) {
  busy = v; form.classList.toggle('busy', v);
  $('#sendBtn').setAttribute('aria-label', v ? 'stop' : 'send');
}

function renderSources(el, sources) {
  el.innerHTML = '';
  const titles = (sources || []).slice(0, 6).map(source => source.title).filter(Boolean);
  if (!titles.length) return;
  const label = document.createElement('span'); label.className = 'label'; label.textContent = t('sources'); el.appendChild(label);
  titles.forEach(title => {
    const item = document.createElement('span'); item.className = 'source-item'; item.textContent = title; el.appendChild(item);
  });
}

function addMsg(role, content, sources, waiting) {
  const el = document.createElement('article'); el.className = 'msg ' + role;
  if (role === 'user') {
    const b = document.createElement('div'); b.className = 'bubble'; b.textContent = content; el.appendChild(b);
    thread.appendChild(el); stick(); return { el };
  }
  el.innerHTML = '<div class="wait"><span class="dots"><i></i><i></i><i></i></span><span class="status"></span></div><div class="body"></div><div class="err"></div><div class="sources"></div><div class="actions"></div>';
  const o = { el, wait: el.querySelector('.wait'), status: el.querySelector('.status'), body: el.querySelector('.body'),
              err: el.querySelector('.err'), src: el.querySelector('.sources'), actions: el.querySelector('.actions') };
  if (!waiting) o.wait.remove(); else o.status.textContent = t('thinking');
  if (content) { o.body.innerHTML = md(content); addCopy(o, content); }
  renderSources(o.src, sources);
  thread.appendChild(el); stick(); return o;
}

function addCopy(o, text) {
  o.actions.innerHTML = '';
  const b = document.createElement('button'); b.type = 'button'; b.textContent = t('copy');
  b.onclick = () => navigator.clipboard?.writeText(text).then(() => { b.textContent = t('copied'); setTimeout(() => { b.textContent = t('copy'); }, 1300); });
  o.actions.appendChild(b);
}

function showChat() {
  thread.innerHTML = '';
  $('#welcome').classList.toggle('hidden', !!(cur && cur.messages.length));
  if (cur) cur.messages.forEach(m => addMsg(m.role === 'user' ? 'user' : 'bot', m.content, m.sources, false));
  pinned = true; stick(); renderDrawer();
}
function newChat() { if (busy) return; cur = null; if (window.Shell) window.Shell.go('chat'); showChat(); input.focus(); }
function openChat(id) { if (busy) return; cur = chats.find(c => c.id === id) || null; if (window.Shell) window.Shell.go('chat'); showChat(); }
window.askAI = text => { if (window.Shell) window.Shell.go('chat'); send(text); };

/* ============ الإرسال والـ Streaming ============ */
async function send(text) {
  text = (text || '').trim();
  if (!text || busy) return;

  if (!cur) {
    cur = { id: Date.now().toString(36), title: text.slice(0, 48), messages: [], updated: Date.now() };
    chats.unshift(cur);
  }
  $('#welcome').classList.add('hidden');
  cur.messages.push({ role: 'user', content: text });
  addMsg('user', text);
  const bot = addMsg('bot', '', [], true);

  input.value = ''; autosize(); setBusy(true); pinned = true;
  ctrl = new AbortController();

  let acc = '', sources = [], failed = null, raf = 0;
  const paint = () => {
    raf = 0;
    if (bot.wait) { bot.wait.remove(); bot.wait = null; }
    bot.body.innerHTML = md(acc); stick();
  };

  try {
    const res = await fetch('/api/chat', {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, signal: ctrl.signal,
      body: JSON.stringify({ messages: cur.messages.map(m => ({ role: m.role, content: m.content })), lang })
    });
    if (!res.ok || !res.body) {
      failed = res.status === 429 ? 'rate' : 'generic';
    } else {
      const reader = res.body.getReader(), dec = new TextDecoder();
      let buf = '';
      for (;;) {
        const { value, done } = await reader.read();
        if (done) break;
        buf += dec.decode(value, { stream: true });
        let i;
        while ((i = buf.indexOf('\n\n')) >= 0) {
          const frame = buf.slice(0, i); buf = buf.slice(i + 2);
          const line = frame.split('\n').find(l => l.startsWith('data:'));
          if (!line) continue;
          let ev; try { ev = JSON.parse(line.slice(5)); } catch { continue; }
          if (ev.type === 'text') { acc += ev.text; if (!raf) raf = requestAnimationFrame(paint); }
          else if (ev.type === 'status' && bot.status) { bot.status.textContent = t('searching') + (ev.query ? ` «${ev.query}»` : '…'); }
          else if (ev.type === 'sources') { sources = ev.sources || []; }
          else if (ev.type === 'error') { failed = ev.code || 'generic'; }
        }
      }
    }
  } catch (e) {
    if (e.name !== 'AbortError') failed = 'network';
  }

  if (raf) cancelAnimationFrame(raf);
  if (bot.wait) { bot.wait.remove(); bot.wait = null; }
  bot.body.innerHTML = acc ? md(acc) : '';
  if (failed) bot.err.textContent = t('err_' + failed) || t('err_generic');
  if (acc) {
    renderSources(bot.src, sources); addCopy(bot, acc);
    cur.messages.push({ role: 'assistant', content: acc, sources });
  } else if (!failed) {
    bot.el.remove();
  }
  cur.updated = Date.now();
  chats = [cur, ...chats.filter(c => c.id !== cur.id)];
  persist(); renderDrawer(); setBusy(false); ctrl = null; stick(); loadLib();
  if (acc && autoSpeak) speakText(acc);
}

/* ============ الإدخال الصوتي والرد المنطوق ============ */
function speakText(text) {
  if (!('speechSynthesis' in window)) return;
  speechSynthesis.cancel();
  const clean = text.replace(/[*_`#\[\]()]/g, '').replace(/https?:\/\/\S+/g, '').slice(0, 4000);
  const utterance = new SpeechSynthesisUtterance(clean);
  utterance.lang = lang === 'ar' ? 'ar-EG' : 'en-US';
  utterance.rate = .95;
  utterance.onend = () => { speaking = false; $('#speakerBtn')?.classList.remove('on'); };
  speaking = true;
  $('#speakerBtn')?.classList.add('on');
  speechSynthesis.speak(utterance);
}

function startVoiceInput() {
  const Recognition = window.SpeechRecognition || window.webkitSpeechRecognition;
  if (!Recognition) {
    window.alert(t('voiceUnsupported'));
    return;
  }
  if (recognition) { recognition.stop(); recognition = null; return; }

  recognition = new Recognition();
  recognition.lang = lang === 'ar' ? 'ar-EG' : 'en-US';
  recognition.interimResults = true;
  recognition.continuous = false;
  $('#micBtn').classList.add('listening');
  $('#micBtn').title = t('voiceListening');

  recognition.onresult = event => {
    let finalText = '', interimText = '';
    for (let i = event.resultIndex; i < event.results.length; i++) {
      const chunk = event.results[i][0].transcript;
      if (event.results[i].isFinal) finalText += chunk;
      else interimText += chunk;
    }
    input.value = finalText || interimText;
    autosize();
  };
  recognition.onend = () => {
    recognition = null;
    $('#micBtn').classList.remove('listening');
    $('#micBtn').title = t('voiceInput');
    const spoken = input.value.trim();
    if (spoken) send(spoken);
  };
  recognition.onerror = () => {
    recognition = null;
    $('#micBtn').classList.remove('listening');
  };
  recognition.start();
}

function toggleSpeechOutput() {
  autoSpeak = !autoSpeak;
  localStorage.setItem('ca.autoSpeak', autoSpeak ? '1' : '0');
  $('#speakerBtn').classList.toggle('on', autoSpeak);
  if (!autoSpeak && 'speechSynthesis' in window) speechSynthesis.cancel();
}

/* ============ الإدخال ============ */
function autosize() { input.style.height = 'auto'; input.style.height = Math.min(input.scrollHeight, 180) + 'px'; }
input.addEventListener('input', autosize);
input.addEventListener('keydown', e => {
  if (e.key === 'Enter' && !e.shiftKey && !e.isComposing && matchMedia('(pointer:fine)').matches) {
    e.preventDefault(); form.requestSubmit();
  }
});
form.addEventListener('submit', e => {
  e.preventDefault();
  if (busy) { ctrl && ctrl.abort(); return; }
  send(input.value);
});

$('#menuBtn').onclick = openDrawer;
$('#scrim').onclick = closeDrawer;
$('#newBtn').onclick = () => { newChat(); closeDrawer(); };
$('#newBtnTop').onclick = newChat;
$('#langBtn').onclick = toggleLang;
$('#themeBtn').onclick = toggleTheme;
document.addEventListener('keydown', e => { if (e.key === 'Escape') closeDrawer(); });
$('#micBtn').onclick = startVoiceInput;
$('#speakerBtn').onclick = toggleSpeechOutput;
$('#speakerBtn').classList.toggle('on', autoSpeak);

/* ============ تشغيل ============ */
applyTheme(localStorage.getItem('ca.theme') || 'auto');
applyLang();
showChat();
loadLib();

if ('serviceWorker' in navigator) {
  window.addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => {}));
}
