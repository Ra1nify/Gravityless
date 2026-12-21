namespace Gravityless.Core.Services.Patches.Plugins;

/// <summary>
/// Injects live DOM dictionary & dynamic pattern i18n into Antigravity renderer webContents
/// while preserving exclusion zones (editors, message bubbles, and custom Gravityless widgets).
/// </summary>
public sealed class RendererLocalizationPlugin : IPatchPlugin
{
    public string Id => "renderer-i18n";
    public string FileName => "04-renderer-i18n.js";
    public int Order => 40;

    public string BuildScript(PatchContext context)
    {
        return $$"""
{{context.PatchStamp}}
module.exports = {
    id: 'renderer-i18n',
    init: function(ctx) {
        const { fs, path, loadedConfig } = ctx;

        function findLocalesDir() {
            const candidates = [
                process.env.GRAVITYLESS_LOCALES_DIR,
                loadedConfig?.LocalesDir,
                path.resolve(ctx.distDir, '..', '..', '..', '..', 'locales'),
                path.resolve(ctx.distDir, '..', '..', '..', '..', 'data', 'locales'),
                path.join(process.env.ProgramFiles || 'C:\\Program Files', 'Gravityless', 'locales'),
                path.join(process.env['ProgramFiles(x86)'] || 'C:\\Program Files (x86)', 'Gravityless', 'locales'),
                path.join(process.env.LOCALAPPDATA || '', 'Gravityless', 'locales'),
                path.join(process.env.USERPROFILE || '', '.gravityless', 'locales')
            ].filter(Boolean);
            for (let i = 0; i < candidates.length; i++) {
                try {
                    if (fs.existsSync(candidates[i])) return candidates[i];
                } catch (_) {}
            }
            return null;
        }

        function readDict(lang) {
            try {
                const dir = findLocalesDir();
                if (dir) {
                    const fp = path.join(dir, lang + '.json');
                    if (fs.existsSync(fp)) {
                        const parsed = JSON.parse(fs.readFileSync(fp, 'utf8'));
                        delete parsed._meta;
                        delete parsed['@metadata'];
                        return parsed;
                    }
                }
            } catch (_) {}
            return {};
        }

        function translateDynamic(text) {
            const rawLang = String(window.__gravityless_lang || '').toLowerCase();
            const key = (rawLang === 'zh-tw' || rawLang === 'zh-hk' || rawLang === 'zh-mo' || rawLang.startsWith('zh-hant')) ? 'zh-Hant'
                : rawLang.startsWith('zh') ? 'zh-Hans'
                : rawLang.startsWith('ja') ? 'ja'
                : rawLang.startsWith('ko') ? 'ko'
                : rawLang.startsWith('fr') ? 'fr'
                : rawLang.startsWith('de') ? 'de'
                : rawLang.startsWith('es') ? 'es'
                : 'en';
            if (key === 'en') return null;

            const T = {
                'zh-Hans': { credits: '可用 AI 积分: ', resets: '重置倒计时: ', lt1m: '不到 1 分钟', d: ' 天 ', h: ' 小时 ', m: ' 分钟', limit: ' 配额限制', dailyLimit: '每日配额限制', weeklyLimit: '每周配额限制', versionPrefix: '版本 ', days: ' 天', comments: ' 条批注', agents: ' 个 Agent 正在运行', weekly: '每周', fiveHour: '5 小时', usedQuota: (s, dur) => `已使用部分${s}额度，将于 ${dur} 后完全刷新。`, feedbackAs: (u) => `以 ${u} 身份发送反馈`, permDel: (p, n) => `永久删除 ${p}（含 ${n} 个活跃对话）。`, inclConv: (n) => `，含 ${n} 个活跃对话。`, activeConv: (n) => `${n} 个活跃对话。` },
                'zh-Hant': { credits: '可用 AI 點數: ', resets: '重設倒數: ', lt1m: '不到 1 分鐘', d: ' 天 ', h: ' 小時 ', m: ' 分鐘', limit: ' 配額限制', dailyLimit: '每日配額限制', weeklyLimit: '每週配額限制', versionPrefix: '版本 ', days: ' 天', comments: ' 則註解', agents: ' 個 Agent 正在執行', weekly: '每週', fiveHour: '5 小時', usedQuota: (s, dur) => `已使用部分${s}額度，將於 ${dur} 後完全重新整理。`, feedbackAs: (u) => `以 ${u} 身分傳送意見回饋`, permDel: (p, n) => `永久刪除 ${p}（含 ${n} 個作用中對話）。`, inclConv: (n) => `，含 ${n} 個作用中對話。`, activeConv: (n) => `${n} 個作用中對話。` },
                'ja': { credits: '利用可能な AI クレジット: ', resets: 'リセットまで: ', lt1m: '1 分未満', d: '日 ', h: '時間 ', m: '分', limit: ' 制限', dailyLimit: '1日の制限', weeklyLimit: '週間制限', versionPrefix: 'バージョン ', days: ' 日', comments: ' 件のコメント', agents: ' 個のエージェントが実行中', weekly: '週間', fiveHour: '5時間', usedQuota: (s, dur) => `${s}上限の一部を使用済みです。${dur} 後に完全にリセットされます。`, feedbackAs: (u) => `${u} としてフィードバックを送信`, permDel: (p, n) => `${p}（アクティブな会話 ${n} 件を含む）を完全に削除します。`, inclConv: (n) => `（アクティブな会話 ${n} 件を含む）。`, activeConv: (n) => `アクティブな会話 ${n} 件。` },
                'ko': { credits: '사용 가능한 AI 크레딧: ', resets: '초기화까지: ', lt1m: '1분 미만', d: '일 ', h: '시간 ', m: '분', limit: ' 한도', dailyLimit: '일일 한도', weeklyLimit: '주간 한도', versionPrefix: '버전 ', days: '일', comments: '개의 댓글', agents: '개 에이전트 실행 중', weekly: '주간', fiveHour: '5시간', usedQuota: (s, dur) => `${s} 한도의 일부를 사용했습니다. ${dur} 후 완전히 초기화됩니다.`, feedbackAs: (u) => `${u}(으)로 피드백 보내기`, permDel: (p, n) => `${p} 및 활성 대화 ${n}개를 영구 삭제합니다.`, inclConv: (n) => ` (활성 대화 ${n}개 포함).`, activeConv: (n) => `활성 대화 ${n}개.` },
                'fr': { credits: 'Crédits IA disponibles : ', resets: 'Réinitialisation dans ', lt1m: 'moins de 1 min', d: ' j ', h: ' h ', m: ' min', limit: ' limite', dailyLimit: 'Limite quotidienne', weeklyLimit: 'Limite hebdomadaire', versionPrefix: 'Version ', days: ' j', comments: ' commentaire(s)', agents: ' agent(s) en cours', weekly: 'hebdomadaire', fiveHour: '5 heures', usedQuota: (s, dur) => `Une partie de votre limite ${s} est utilisée ; réinitialisation complète dans ${dur}.`, feedbackAs: (u) => `Envoyer un commentaire en tant que ${u}`, permDel: (p, n) => `Supprimer définitivement ${p} avec ${n} conversation(s) active(s).`, inclConv: (n) => ` dont ${n} conversation(s) active(s).`, activeConv: (n) => `${n} conversation(s) active(s).` },
                'de': { credits: 'Verfügbares KI-Guthaben: ', resets: 'Zurücksetzung in ', lt1m: 'unter 1 Min.', d: ' T ', h: ' Std. ', m: ' Min.', limit: ' Limit', dailyLimit: 'Tageslimit', weeklyLimit: 'Wochenlimit', versionPrefix: 'Version ', days: ' Tage', comments: ' Kommentar(e)', agents: ' Agent(en) aktiv', weekly: 'wöchentliches', fiveHour: '5-Stunden-', usedQuota: (s, dur) => `Ein Teil Ihres ${s} Limits wurde verbraucht; vollständige Aktualisierung in ${dur}.`, feedbackAs: (u) => `Feedback senden als ${u}`, permDel: (p, n) => `${p} einschließlich ${n} aktiver Unterhaltung(en) dauerhaft löschen.`, inclConv: (n) => ` einschließlich ${n} aktiver Unterhaltung(en).`, activeConv: (n) => `${n} aktive Unterhaltung(en).` },
                'es': { credits: 'Créditos de IA disponibles: ', resets: 'Se restablece en ', lt1m: 'menos de 1 min', d: ' d ', h: ' h ', m: ' min', limit: ' límite', dailyLimit: 'Límite diario', weeklyLimit: 'Límite semanal', versionPrefix: 'Versión ', days: ' días', comments: ' comentario(s)', agents: ' agente(s) en ejecución', weekly: 'semanal', fiveHour: 'de 5 horas', usedQuota: (s, dur) => `Has usado parte de tu límite ${s}; se restablecerá por completo en ${dur}.`, feedbackAs: (u) => `Enviar comentarios como ${u}`, permDel: (p, n) => `Eliminar permanentemente ${p} incluyendo ${n} conversación(es) activa(s).`, inclConv: (n) => ` incluyendo ${n} conversación(es) activa(s).`, activeConv: (n) => `${n} conversación(es) activa(s).` }
            }[key];

            const formatDur = (s) => s
                .replace(/,/g, '')
                .replace(/<\s*1m/gi, T.lt1m)
                .replace(/(\d+)\s*(?:days?|d)\b/gi, '$1' + T.d)
                .replace(/(\d+)\s*(?:hours?|h)\b/gi, '$1' + T.h)
                .replace(/(\d+)\s*(?:minutes?|m)\b/gi, '$1' + T.m)
                .replace(/\s+/g, ' ')
                .trim();

            let m = text.match(/^Available AI credits:\s*(.+)$/);
            if (m) return T.credits + m[1];

            m = text.match(/^Resets in\s+(.+)$/);
            if (m) return T.resets + formatDur(m[1]);

            m = text.match(/^(\d+[smhd])\s+limit$/i);
            if (m) return m[1] + T.limit;

            if (/^Daily limit$/i.test(text)) return T.dailyLimit;
            if (/^Weekly limit$/i.test(text)) return T.weeklyLimit;

            m = text.match(/^Version\s+([0-9][0-9A-Za-z._+-]*)$/);
            if (m) return T.versionPrefix + m[1];

            m = text.match(/^(\d+)\s+days?$/i);
            if (m) return m[1] + T.days;

            m = text.match(/^(\d+)\s+comments?$/i);
            if (m) return m[1] + T.comments;

            m = text.match(/^(\d+)\s+agents?\s+running$/i);
            if (m) return m[1] + T.agents;

            m = text.match(/^You have used some of your (weekly|5-hour) limit,\s*it will fully refresh in (.+)\.$/i);
            if (m) return T.usedQuota(m[1].toLowerCase() === 'weekly' ? T.weekly : T.fiveHour, formatDur(m[2]));

            m = text.match(/^Send feedback as (.+)$/i);
            if (m) return T.feedbackAs(m[1]);

            m = text.match(/^Permanently delete (.+?) including (\d+)\s+active conversations?\.?$/i);
            if (m) return T.permDel(m[1], m[2]);

            m = text.match(/^including\s+(\d+)\s+active conversations?\.?$/i);
            if (m) return T.inclConv(m[1]);

            m = text.match(/^(\d+)\s+active conversations?\.?$/i);
            if (m) return T.activeConv(m[1]);

            return null;
        }

        function mapToNativeLocale(lang) {
            const raw = String(lang || '').toLowerCase();
            if (raw === 'zh-tw' || raw === 'zh-hk' || raw === 'zh-mo' || raw.startsWith('zh-hant')) return 'zh-TW';
            if (raw.startsWith('zh')) return 'zh-CN';
            if (raw.startsWith('ja')) return 'ja';
            if (raw.startsWith('ko')) return 'ko';
            if (raw.startsWith('fr')) return 'fr';
            if (raw.startsWith('de')) return 'de';
            if (raw.startsWith('es')) return 'es';
            if (raw.startsWith('pt')) return 'pt-BR';
            return 'en';
        }

        function injectI18n(wc) {
            const loc = global.__gravitylessLocale || process.env.GRAVITYLESS_LOCALE || 'zh-CN';
            if (ctx.theme && ctx.theme.rendererTranslation === false) {
                if (wc && typeof wc.executeJavaScript === 'function') {
                    try {
                        wc.executeJavaScript("try{if(localStorage.getItem('agy.locale')!=='en')localStorage.setItem('agy.locale','en');}catch(_){}").catch(() => {});
                    } catch (_) {}
                }
                return;
            }
            if (!wc || typeof wc.executeJavaScript !== 'function') return;
            const nativeLoc = mapToNativeLocale(loc);
            const dict = readDict(loc);
            const ds = JSON.stringify(dict);
            const code = `
            (function() {
                window.__gravityless_lang = ${JSON.stringify(loc)};
                window.__gravityless_i18n_dict = ${ds};
                try {
                    if (localStorage.getItem('agy.locale') !== ${JSON.stringify(nativeLoc)}) {
                        localStorage.setItem('agy.locale', ${JSON.stringify(nativeLoc)});
                    }
                } catch (_) {}

                const EXCLUDED_TAGS = ['PRE', 'CODE', 'SAMP', 'KBD', 'TEXTAREA', 'INPUT', 'SELECT', 'OPTION', 'SCRIPT', 'STYLE', 'SVG', 'NOSCRIPT', 'CANVAS'];
                const EXCLUDED_SELECTORS = [
                    'pre', 'code', 'samp', 'kbd', 'textarea', 'input', 'select', 'option', 'svg',
                    '.monaco-editor', '.monaco-diff-editor', '.cm-editor', '.shiki', '.hljs',
                    '[data-code-block]', '[data-language]', '.syntax-highlighter',
                    '.xterm', '.terminal', '.console-output',
                    '[contenteditable]', '[role="textbox"]', '[role="code"]', '[role="document"]',
                    '[data-testid="user-message-bubble"]',
                    '[data-testid="planner-response-text"]',
                    '.agent-thought-content', '.file-content', '.diff-line',
                    '[data-testid="file-preview"]', '[data-testid="pdf-viewport"]',
                    '.markdown-body', '.prose',
                    '.gl-cwe-wrap'
                ].join(', ');

                const LEAF_EXCLUDED = '.monaco-editor, .monaco-diff-editor, .cm-editor, .xterm, .terminal, .gl-cwe-wrap';
                const UI_CHROME_SELECTORS = [
                    'button', 'a', 'label', 'th', 'h1', 'h2', 'h3', 'h4', 'h5', 'h6',
                    'nav', 'header', 'aside', 'summary',
                    '[role="button"]', '[role="menuitem"]', '[role="tab"]', '[role="option"]',
                    '[role="switch"]', '[role="checkbox"]', '[role="radio"]', '[role="heading"]',
                    '[role="dialog"]', '[role="menu"]', '[role="listbox"]', '[role="tooltip"]',
                    '[role="tablist"]', '[data-radix-popper-content-wrapper]'
                ].join(', ');

                function isAllowed(el) {
                    if (!el || !el.closest) return false;
                    if (EXCLUDED_TAGS.includes(el.tagName)) return false;
                    if (el.closest(EXCLUDED_SELECTORS)) return false;
                    return true;
                }

                function hasIdentifierBoundary(node, orig) {
                    const boundaryRe = /[A-Za-z0-9_./\\$@:-]/;
                    if (orig.length > 0 && !/^\s/.test(orig)) {
                        const prev = node.previousSibling;
                        if (prev && (prev.nodeType === Node.TEXT_NODE || prev.nodeType === Node.ELEMENT_NODE)) {
                            const prevText = prev.textContent || '';
                            if (prevText.length > 0 && boundaryRe.test(prevText[prevText.length - 1])) {
                                return true;
                            }
                        }
                    }
                    if (orig.length > 0 && !/\s$/.test(orig)) {
                        const next = node.nextSibling;
                        if (next && (next.nodeType === Node.TEXT_NODE || next.nodeType === Node.ELEMENT_NODE)) {
                            const nextText = next.textContent || '';
                            if (nextText.length > 0 && boundaryRe.test(nextText[0])) {
                                return true;
                            }
                        }
                    }
                    return false;
                }

                function isShortUiTerm(trimmed) {
                    return trimmed.length <= 20 && /^[A-Za-z][A-Za-z0-9-]*$/.test(trimmed);
                }

                ${translateDynamic.toString()}

                function resolveTranslation(trimmed) {
                    const d = window.__gravityless_i18n_dict;
                    if (d && d[trimmed]) return d[trimmed];
                    if (window.__gravityless_lang === 'en-US') return trimmed;
                    return translateDynamic(trimmed);
                }

                function procText(node) {
                    if (!node || node.nodeType !== Node.TEXT_NODE) return;
                    const parent = node.parentElement;
                    if (!parent || !isAllowed(parent)) return;
                    const currentVal = node.nodeValue;
                    if (node.__gravityless_written !== undefined && currentVal !== node.__gravityless_written) {
                        node.__gravityless_orig = currentVal;
                    }
                    if (node.__gravityless_orig === undefined) {
                        node.__gravityless_orig = currentVal;
                    }
                    const orig = node.__gravityless_orig;
                    const trimmed = orig.trim();
                    if (!trimmed) return;
                    if (hasIdentifierBoundary(node, orig)) return;
                    if (isShortUiTerm(trimmed) && !parent.closest(UI_CHROME_SELECTORS)) return;
                    const target = resolveTranslation(trimmed);
                    if (target) {
                        const trans = orig.replace(trimmed, target);
                        if (node.nodeValue !== trans) {
                            node.nodeValue = trans;
                        }
                        node.__gravityless_written = trans;
                    }
                }

                function procAttrs(el) {
                    if (!el || el.nodeType !== Node.ELEMENT_NODE) return;
                    if (el.closest('.monaco-editor, .monaco-diff-editor, .xterm, .terminal, .gl-cwe-wrap')) return;
                    const d = window.__gravityless_i18n_dict;
                    const isEn = window.__gravityless_lang === 'en-US';
                    if (!d && !isEn) return;

                    const attrs = ['placeholder', 'title', 'aria-label', 'aria-description', 'data-tooltip-content', 'data-tooltip', 'data-tip', 'data-description'];
                    for (let i = 0; i < attrs.length; i++) {
                        const attr = attrs[i];
                        if (!el.hasAttribute(attr)) continue;
                        const origKey = '__gravityless_orig_' + attr;
                        const writtenKey = '__gravityless_written_' + attr;
                        const currentVal = el.getAttribute(attr);
                        if (el[writtenKey] !== undefined && currentVal !== el[writtenKey]) {
                            el[origKey] = currentVal;
                        }
                        if (el[origKey] === undefined) {
                            el[origKey] = currentVal;
                        }
                        const orig = el[origKey];
                        const trimmed = (orig || '').trim();
                        if (!trimmed) continue;
                        const target = resolveTranslation(trimmed);
                        if (target) {
                            const trans = orig.replace(trimmed, target);
                            if (el.getAttribute(attr) !== trans) {
                                el.setAttribute(attr, trans);
                            }
                            el[writtenKey] = trans;
                        }
                    }
                }

                function walk(root) {
                    if (!root) return;
                    if (root.nodeType === Node.ELEMENT_NODE) {
                        if (root.matches && root.matches(LEAF_EXCLUDED)) return;
                        procAttrs(root);
                    } else if (root.nodeType === Node.TEXT_NODE) {
                        procText(root);
                        return;
                    }
                    let child = root.firstChild;
                    while (child) {
                        walk(child);
                        child = child.nextSibling;
                    }
                }

                let pending = false;
                function scheduleWalk() {
                    if (pending) return;
                    pending = true;
                    requestAnimationFrame(() => {
                        pending = false;
                        walk(document.body);
                    });
                }

                window.__gravityless_set_lang = function(newLang, newDict) {
                    window.__gravityless_lang = newLang;
                    window.__gravityless_i18n_dict = newDict || {};
                    scheduleWalk();
                };

                const obs = new MutationObserver((mutations) => {
                    let shouldWalk = false;
                    for (let i = 0; i < mutations.length; i++) {
                        const m = mutations[i];
                        if (m.type === 'childList' && m.addedNodes.length > 0) {
                            shouldWalk = true;
                            break;
                        } else if (m.type === 'characterData') {
                            if (m.target.nodeValue !== m.target.__gravityless_written) {
                                shouldWalk = true;
                                break;
                            }
                        } else if (m.type === 'attributes') {
                            const writtenKey = '__gravityless_written_' + m.attributeName;
                            if (m.target[writtenKey] === undefined || m.target.getAttribute(m.attributeName) !== m.target[writtenKey]) {
                                shouldWalk = true;
                                break;
                            }
                        }
                    }
                    if (shouldWalk) scheduleWalk();
                });

                if (document.body) {
                    obs.observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['placeholder', 'title', 'aria-label', 'aria-description', 'data-tooltip-content', 'data-tooltip', 'data-tip', 'data-description'] });
                    scheduleWalk();
                } else {
                    document.addEventListener('DOMContentLoaded', () => {
                        obs.observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['placeholder', 'title', 'aria-label', 'aria-description', 'data-tooltip-content', 'data-tooltip', 'data-tip', 'data-description'] });
                        scheduleWalk();
                    });
                }
            })();
            `;
            try {
                wc.executeJavaScript(code).catch(() => {});
            } catch (_) {}
        }

        function broadcastLocaleToAll(newLang, allWc) {
            const enabled = !ctx.theme || ctx.theme.rendererTranslation !== false;
            const effectiveLang = enabled ? newLang : 'en-US';
            const nativeLoc = enabled ? mapToNativeLocale(effectiveLang) : 'en';
            const dict = enabled ? readDict(effectiveLang) : {};
            const code = 'window.__gravityless_lang = ' + JSON.stringify(effectiveLang) + '; '
                + 'try { if (localStorage.getItem("agy.locale") !== ' + JSON.stringify(nativeLoc) + ') localStorage.setItem("agy.locale", ' + JSON.stringify(nativeLoc) + '); } catch (_) {} '
                + 'if (window.__gravityless_set_lang) { window.__gravityless_set_lang('
                + JSON.stringify(effectiveLang) + ', ' + JSON.stringify(dict) + '); } '
                + 'try { window.dispatchEvent(new CustomEvent("gl:lang-changed", { detail: ' + JSON.stringify(effectiveLang) + ' })); } catch (_) {}';
            for (const wc of allWc) {
                try {
                    if (!wc.isDestroyed()) {
                        if (enabled) injectI18n(wc);
                        wc.executeJavaScript(code).catch(function () {});
                    }
                } catch (_) {}
            }
        }

        ctx.onDomReady(injectI18n);
        ctx.onThemeReload(function(allWc) {
            const loc = global.__gravitylessLocale || process.env.GRAVITYLESS_LOCALE || 'zh-CN';
            broadcastLocaleToAll(loc, allWc);
        });
        ctx.onLocaleChanged(broadcastLocaleToAll);
    }
};
""";
    }
}
