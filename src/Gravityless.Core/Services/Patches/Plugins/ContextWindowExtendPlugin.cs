namespace Gravityless.Core.Services.Patches.Plugins;

/// <summary>
/// Appends extended token breakdown, last-turn API usage, and model/checkpointer specs
/// to Antigravity's native context-usage popover panel.
/// </summary>
public sealed class ContextWindowExtendPlugin : IPatchPlugin
{
    public string Id => "context-window-extend";
    public string FileName => "05-context-window-extend.js";
    public int Order => 50;

    public string BuildScript(PatchContext context)
    {
        return $$"""
{{context.PatchStamp}}
module.exports = {
    id: 'context-window-extend',
    init: function(ctx) {
        const { theme } = ctx;
        const isHubUrl = ctx.utils.isHubUrl;

        function buildWidgetCss(isLight) {
            const fgPrimary = isLight ? 'rgba(0, 0, 0, 0.8956)' : '#FFFFFF';
            const fgSecondary = isLight ? 'rgba(0, 0, 0, 0.6063)' : 'rgba(255, 255, 255, 0.76)';
            const fgTertiary = isLight ? 'rgba(0, 0, 0, 0.4458)' : 'rgba(255, 255, 255, 0.52)';
            const divider = isLight ? 'rgba(0, 0, 0, 0.08)' : 'rgba(255, 255, 255, 0.10)';
            const hoverBg = isLight ? 'rgba(0, 0, 0, 0.05)' : 'rgba(255, 255, 255, 0.08)';
            const trackBg = isLight ? 'rgba(0, 0, 0, 0.07)' : 'rgba(255, 255, 255, 0.09)';

            return `
.gl-cwe-wrap {
    border-top: 1px solid var(--border, ${divider}) !important;
    padding: 10px 12px 12px 12px !important;
    display: flex !important;
    flex-direction: column !important;
    gap: 8px !important;
    font-size: 12px !important;
    line-height: 1.4 !important;
    color: var(--foreground, ${fgPrimary}) !important;
}
.gl-cwe-hdr {
    display: flex !important;
    align-items: center !important;
    justify-content: space-between !important;
    gap: 8px !important;
}
.gl-cwe-title {
    font-size: 11px !important;
    font-weight: 600 !important;
    color: var(--muted-foreground, ${fgSecondary}) !important;
    letter-spacing: 0.01em !important;
}
.gl-cwe-refresh {
    appearance: none !important;
    border: 0 !important;
    background: transparent !important;
    color: var(--muted-foreground, ${fgSecondary}) !important;
    width: 22px !important;
    height: 22px !important;
    border-radius: 6px !important;
    display: inline-flex !important;
    align-items: center !important;
    justify-content: center !important;
    cursor: pointer !important;
    padding: 0 !important;
    transition: background-color 120ms ease, color 120ms ease !important;
}
.gl-cwe-refresh:hover {
    background: var(--secondary, ${hoverBg}) !important;
    color: var(--foreground, ${fgPrimary}) !important;
}
.gl-cwe-refresh.spinning svg {
    animation: gl-cwe-spin 0.8s linear infinite !important;
}
@keyframes gl-cwe-spin {
    from { transform: rotate(0deg); }
    to { transform: rotate(360deg); }
}
.gl-cwe-sec {
    display: flex !important;
    flex-direction: column !important;
    gap: 4px !important;
}
.gl-cwe-sub {
    font-size: 11px !important;
    font-weight: 500 !important;
    color: var(--muted-foreground, ${fgTertiary}) !important;
}
.gl-cwe-row {
    display: flex !important;
    align-items: center !important;
    justify-content: space-between !important;
    gap: 8px !important;
    font-size: 11.5px !important;
    font-variant-numeric: tabular-nums !important;
}
.gl-cwe-k {
    color: var(--muted-foreground, ${fgSecondary}) !important;
    overflow: hidden !important;
    text-overflow: ellipsis !important;
    white-space: nowrap !important;
    min-width: 0 !important;
}
.gl-cwe-v {
    color: var(--foreground, ${fgPrimary}) !important;
    font-weight: 500 !important;
    white-space: nowrap !important;
    flex-shrink: 0 !important;
}
.gl-cwe-v-muted {
    color: var(--muted-foreground, ${fgTertiary}) !important;
    font-weight: 400 !important;
    margin-left: 4px !important;
}
.gl-cwe-bar {
    height: 3px !important;
    border-radius: 9999px !important;
    background: ${trackBg} !important;
    overflow: hidden !important;
    margin-top: 1px !important;
}
.gl-cwe-bar-fill {
    height: 100% !important;
    border-radius: 9999px !important;
    background: var(--foreground, ${fgSecondary}) !important;
    opacity: 0.55 !important;
}
.gl-cwe-muted-msg {
    font-size: 11.5px !important;
    color: var(--muted-foreground, ${fgTertiary}) !important;
}
`;
        }

        function gravitylessContextWindowExtendMain() {
            if (!/^https?:\/\/(127\.0\.0\.1|localhost)(:\d+)?$/i.test(window.location.origin || '')) return;
            if (window.__gravitylessContextWindowExtendInstalled) return;
            window.__gravitylessContextWindowExtendInstalled = true;

            const SVG_NS = 'http://www.w3.org/2000/svg';
            const TOKEN_GROUP_LABELS = {
                1: ['系统提示', 'System prompt'],
                SYSTEM_PROMPT: ['系统提示', 'System prompt'],
                TOKEN_TYPE_SYSTEM_PROMPT: ['系统提示', 'System prompt'],
                2: ['工具定义', 'Tools'],
                TOOLS: ['工具定义', 'Tools'],
                TOKEN_TYPE_TOOLS: ['工具定义', 'Tools'],
                3: ['规则', 'Rules'],
                RULES: ['规则', 'Rules'],
                TOKEN_TYPE_RULES: ['规则', 'Rules'],
                4: ['MCP 工具', 'MCP tools'],
                MCP_TOOLS: ['MCP 工具', 'MCP tools'],
                TOKEN_TYPE_MCP_TOOLS: ['MCP 工具', 'MCP tools'],
                5: ['技能', 'Skills'],
                SKILLS: ['技能', 'Skills'],
                TOKEN_TYPE_SKILLS: ['技能', 'Skills'],
                6: ['子智能体', 'Subagents'],
                SUBAGENTS: ['子智能体', 'Subagents'],
                TOKEN_TYPE_SUBAGENTS: ['子智能体', 'Subagents'],
                7: ['对话消息', 'Messages'],
                CHAT_MESSAGES: ['对话消息', 'Messages'],
                TOKEN_TYPE_CHAT_MESSAGES: ['对话消息', 'Messages'],
                8: ['工作流', 'Workflows'],
                WORKFLOWS: ['工作流', 'Workflows'],
                TOKEN_TYPE_WORKFLOWS: ['工作流', 'Workflows'],
                9: ['插件', 'Plugins'],
                PLUGINS: ['插件', 'Plugins'],
                TOKEN_TYPE_PLUGINS: ['插件', 'Plugins'],
                10: ['流程', 'Flows'],
                FLOWS: ['流程', 'Flows'],
                TOKEN_TYPE_FLOWS: ['流程', 'Flows']
            };

            const cacheByCascade = new Map();
            let modelCatalog = null;
            let modelCatalogInflight = null;
            let lastActiveCascadeId = '';
            let lastActiveTrajCtx = null;
            let lastActiveModelLabel = '';
            let enabled = true;
            let syncRaf = 0;

            function isZh() {
                // Antigravity's official i18n stores its choice in agy.locale; Gravityless
                // no longer injects translations or sets __gravityless_lang.
                let stored = '';
                try { stored = window.localStorage ? (window.localStorage.getItem('agy.locale') || '') : ''; } catch (_) {}
                const lang = String(stored || document.documentElement.lang || '').toLowerCase();
                return lang.startsWith('zh') || (!lang && String(navigator.language || '').toLowerCase().startsWith('zh'));
            }
            function tr(zh, en) {
                return isZh() ? zh : en;
            }
            function parseNum(v) {
                if (typeof v === 'number') return Number.isFinite(v) ? v : 0;
                if (typeof v === 'string' && v) {
                    const n = Number(v);
                    return Number.isFinite(n) ? n : 0;
                }
                return 0;
            }
            function formatK(n) {
                const v = Math.max(0, Number(n) || 0);
                if (v <= 0) return '0';
                if (v < 1000) return String(Math.round(v));
                if (v >= 1000000) return (v / 1000000).toFixed(1).replace(/\.0$/, '') + 'M';
                if (v >= 100000) return Math.round(v / 1000) + 'K';
                return (v / 1000).toFixed(1).replace(/\.0$/, '') + 'K';
            }
            function getCsrfToken() {
                try {
                    if (window.__APP_CONFIG__ && window.__APP_CONFIG__.csrfToken) {
                        return String(window.__APP_CONFIG__.csrfToken);
                    }
                    if (window.localStorage) {
                        const tok = window.localStorage.getItem('agy_session_csrf_token');
                        if (tok) return tok;
                    }
                } catch (_) {}
                return '';
            }
            function el(tag, className, text) {
                const node = document.createElement(tag);
                if (className) node.className = className;
                if (text !== undefined && text !== null) node.textContent = String(text);
                return node;
            }
            function createRefreshSvg() {
                const svg = document.createElementNS(SVG_NS, 'svg');
                svg.setAttribute('viewBox', '0 0 16 16');
                svg.setAttribute('width', '13');
                svg.setAttribute('height', '13');
                svg.setAttribute('fill', 'none');
                svg.setAttribute('aria-hidden', 'true');
                const p = document.createElementNS(SVG_NS, 'path');
                p.setAttribute('d', 'M13.2 8a5.2 5.2 0 1 1-1.38-3.54M13.5 2.4v2.7h-2.7');
                p.setAttribute('stroke', 'currentColor');
                p.setAttribute('stroke-width', '1.4');
                p.setAttribute('stroke-linecap', 'round');
                p.setAttribute('stroke-linejoin', 'round');
                svg.appendChild(p);
                return svg;
            }

            function readFiberContext(node) {
                const out = { cascadeId: '', modelLabel: '', trajCtx: null };
                if (!node) return out;
                try {
                    const keys = Object.keys(node);
                    let fk = '';
                    for (let i = 0; i < keys.length; i++) {
                        if (keys[i].startsWith('__reactFiber$') || keys[i].startsWith('__reactInternalInstance$')) {
                            fk = keys[i];
                            break;
                        }
                    }
                    if (!fk) return out;
                    let cur = node[fk];
                    let hops = 0;
                    while (cur && hops < 250) {
                        const props = cur.memoizedProps;
                        if (props && typeof props === 'object') {
                            if (!out.cascadeId) {
                                if (typeof props.conversationId === 'string' && props.conversationId) {
                                    out.cascadeId = props.conversationId;
                                } else if (typeof props.cascadeId === 'string' && props.cascadeId) {
                                    out.cascadeId = props.cascadeId;
                                }
                            }
                            if (!out.modelLabel && props.currentModelConfig && props.currentModelConfig.label) {
                                out.modelLabel = String(props.currentModelConfig.label);
                            }
                            if (!out.trajCtx && props.value && typeof props.value === 'object' &&
                                typeof props.value.peek === 'function' && typeof props.value.listen === 'function') {
                                out.trajCtx = props.value;
                            }
                        }
                        cur = cur.return;
                        hops++;
                    }
                } catch (_) {}
                return out;
            }

            function resolveActiveContext(panel) {
                const pCtx = readFiberContext(panel);
                if (pCtx.cascadeId) {
                    lastActiveCascadeId = pCtx.cascadeId;
                    if (pCtx.trajCtx) lastActiveTrajCtx = pCtx.trajCtx;
                    if (pCtx.modelLabel) lastActiveModelLabel = pCtx.modelLabel;
                }
                const triggers = document.querySelectorAll('button[data-testid="context-usage-indicator"]');
                let chosen = null;
                for (let i = 0; i < triggers.length; i++) {
                    const t = triggers[i];
                    if (t.getAttribute('aria-expanded') === 'true' || t.getAttribute('data-state') === 'open') {
                        chosen = t;
                        break;
                    }
                }
                if (!chosen && triggers.length === 1) {
                    chosen = triggers[0];
                }
                if (chosen) {
                    const tCtx = readFiberContext(chosen);
                    if (tCtx.cascadeId) lastActiveCascadeId = tCtx.cascadeId;
                    if (tCtx.trajCtx) lastActiveTrajCtx = tCtx.trajCtx;
                    const form = chosen.closest('form') || chosen.parentElement?.parentElement;
                    const modelBtn = form ? form.querySelector('button[data-testid="model-selector-trigger"]') : null;
                    if (modelBtn) {
                        const lbl = modelBtn.getAttribute('data-model-label') || modelBtn.textContent || '';
                        if (lbl.trim()) lastActiveModelLabel = lbl.trim();
                    } else if (tCtx.modelLabel) {
                        lastActiveModelLabel = tCtx.modelLabel;
                    }
                }
                return {
                    cascadeId: lastActiveCascadeId,
                    trajCtx: lastActiveTrajCtx,
                    modelLabel: lastActiveModelLabel
                };
            }

            function extractChatModel(item) {
                if (!item || typeof item !== 'object') return null;
                if (item.chatModel && typeof item.chatModel === 'object') return item.chatModel;
                if (item.metadata && item.metadata.case === 'chatModel' && item.metadata.value) return item.metadata.value;
                return null;
            }

            function ensureCache(cascadeId) {
                let entry = cacheByCascade.get(cascadeId);
                if (!entry) {
                    entry = {
                        offset: 0,
                        latestChatModel: null,
                        agentCwu: null,
                        loading: false,
                        error: '',
                        lastFetchedAt: 0,
                        inflight: null
                    };
                    cacheByCascade.set(cascadeId, entry);
                }
                return entry;
            }

            function ingestFromAgentState(cascadeId, agentState) {
                if (!cascadeId || !agentState || typeof agentState !== 'object') return;
                const entry = ensureCache(cascadeId);
                const slice = agentState.trajectorySlice;
                if (slice) {
                    const total = parseNum(slice.totalGeneratorMetadataLength);
                    if (total > 0 && total < entry.offset) {
                        entry.offset = 0;
                        entry.latestChatModel = null;
                    }
                    const list = slice.generatorMetadatasInSlice;
                    if (Array.isArray(list) && list.length > 0) {
                        for (let i = list.length - 1; i >= 0; i--) {
                            const cm = extractChatModel(list[i]);
                            if (cm) {
                                entry.latestChatModel = cm;
                                break;
                            }
                        }
                        if (total > 0 && total >= list.length) {
                            entry.offset = Math.max(entry.offset, total);
                        }
                    }
                }
                if (agentState.contextWindowUsage) {
                    entry.agentCwu = agentState.contextWindowUsage;
                }
            }

            async function callLsRpc(method, payload) {
                const headers = {
                    'Content-Type': 'application/json',
                    'Connect-Protocol-Version': '1'
                };
                const csrf = getCsrfToken();
                if (csrf) headers['x-codeium-csrf-token'] = csrf;
                const resp = await window.fetch(window.location.origin + '/exa.language_server_pb.LanguageServerService/' + method, {
                    method: 'POST',
                    headers,
                    body: JSON.stringify(payload || {})
                });
                if (!resp.ok) throw new Error('HTTP ' + resp.status);
                return await resp.json();
            }

            function ensureModelCatalog() {
                if (modelCatalog) return Promise.resolve(modelCatalog);
                if (modelCatalogInflight) return modelCatalogInflight;
                modelCatalogInflight = (async () => {
                    try {
                        const res = await callLsRpc('GetCascadeModelConfigs', {});
                        const list = res && Array.isArray(res.clientModelConfigs) ? res.clientModelConfigs : [];
                        if (list.length > 0) {
                            modelCatalog = list;
                            scheduleSync();
                        }
                    } catch (_) {} finally {
                        modelCatalogInflight = null;
                    }
                    return modelCatalog;
                })();
                return modelCatalogInflight;
            }

            function findCatalogModel(modelLabel, modelDisplayName) {
                if (!Array.isArray(modelCatalog) || modelCatalog.length === 0) return null;
                const targets = [modelDisplayName, modelLabel]
                    .filter(Boolean)
                    .map((s) => String(s).trim().toLowerCase());
                for (let t = 0; t < targets.length; t++) {
                    const q = targets[t];
                    for (let i = 0; i < modelCatalog.length; i++) {
                        const item = modelCatalog[i];
                        if (!item) continue;
                        const lbl = String(item.label || '').trim().toLowerCase();
                        if (lbl && (lbl === q || q.includes(lbl) || lbl.includes(q))) {
                            return item;
                        }
                    }
                }
                return null;
            }

            function refreshCascade(cascadeId, forceTailCheck, trajCtx) {
                if (!cascadeId) return Promise.resolve();
                const entry = ensureCache(cascadeId);
                if (entry.inflight) return entry.inflight;

                let startOffset = entry.offset;
                if (forceTailCheck && startOffset > 2) {
                    startOffset = Math.max(0, startOffset - 2);
                }
                if (startOffset === 0 && trajCtx && typeof trajCtx.peek === 'function') {
                    try {
                        const st = trajCtx.peek(cascadeId);
                        ingestFromAgentState(cascadeId, st);
                        const total = st && st.trajectorySlice ? parseNum(st.trajectorySlice.totalGeneratorMetadataLength) : 0;
                        if (total > 6) startOffset = total - 6;
                    } catch (_) {}
                }

                entry.loading = true;
                entry.error = '';
                scheduleSync();

                const task = (async () => {
                    try {
                        let curOffset = startOffset;
                        let pages = 0;
                        while (pages < 30) {
                            pages++;
                            const res = await callLsRpc('GetCascadeTrajectoryGeneratorMetadata', {
                                cascadeId,
                                generatorMetadataOffset: curOffset
                            });
                            const list = res && Array.isArray(res.generatorMetadata) ? res.generatorMetadata : [];
                            if (list.length === 0) break;
                            for (let i = list.length - 1; i >= 0; i--) {
                                const cm = extractChatModel(list[i]);
                                if (cm) {
                                    entry.latestChatModel = cm;
                                    break;
                                }
                            }
                            curOffset += list.length;
                            entry.offset = Math.max(entry.offset, curOffset);
                            if (list.length < 50) break;
                        }
                        entry.lastFetchedAt = Date.now();
                    } catch (err) {
                        entry.error = String(err && err.message ? err.message : err || 'Error');
                    } finally {
                        entry.loading = false;
                        entry.inflight = null;
                        scheduleSync();
                    }
                })();

                entry.inflight = task;
                return task;
            }

            function computeDetails(entry, agentState) {
                const cm = entry ? entry.latestChatModel : null;
                const usage = cm && cm.usage ? cm.usage : null;
                const ctxMeta = cm && cm.chatStartMetadata && cm.chatStartMetadata.contextWindowMetadata
                    ? cm.chatStartMetadata.contextWindowMetadata : null;
                const cwu = (agentState && agentState.contextWindowUsage) || (entry && entry.agentCwu) || null;

                const input = parseNum(usage && usage.inputTokens);
                const cacheRead = parseNum(usage && usage.cacheReadTokens);
                const cacheWrite = parseNum(usage && usage.cacheWriteTokens);
                const actualInput = input + cacheRead + cacheWrite;
                const output = parseNum(usage && usage.outputTokens);
                const thinking = parseNum(usage && usage.thinkingOutputTokens);
                const max = parseNum(ctxMeta && ctxMeta.maxContextTokens) || parseNum(cwu && cwu.maxContextTokens);

                const rawGroups = (ctxMeta && ctxMeta.tokenBreakdown && Array.isArray(ctxMeta.tokenBreakdown.groups) && ctxMeta.tokenBreakdown.groups.length)
                    ? ctxMeta.tokenBreakdown.groups
                    : ((cwu && Array.isArray(cwu.tokenGroups)) ? cwu.tokenGroups : []);
                const groups = [];
                for (let i = 0; i < rawGroups.length; i++) {
                    const g = rawGroups[i];
                    if (!g) continue;
                    const num = parseNum(g.numTokens);
                    if (num <= 0) continue;
                    const mapped = TOKEN_GROUP_LABELS[g.type];
                    const label = mapped ? tr(mapped[0], mapped[1]) : (g.name || String(g.type || 'Other'));
                    groups.push({ label, tokens: num });
                }
                groups.sort((a, b) => b.tokens - a.tokens);

                return {
                    max,
                    actualInput,
                    input,
                    cacheRead,
                    cacheWrite,
                    output,
                    thinking,
                    modelDisplayName: (cm && cm.modelDisplayName) ? String(cm.modelDisplayName) : '',
                    groups
                };
            }

            function renderExtendSection(panel) {
                if (!enabled || !panel) return;

                const ctx = resolveActiveContext(panel);
                const cascadeId = ctx.cascadeId;
                const entry = cascadeId ? ensureCache(cascadeId) : null;
                const agentState = (cascadeId && ctx.trajCtx && typeof ctx.trajCtx.peek === 'function')
                    ? ctx.trajCtx.peek(cascadeId)
                    : null;

                if (cascadeId && agentState) {
                    ingestFromAgentState(cascadeId, agentState);
                }
                if (cascadeId && entry && !entry.inflight && (Date.now() - entry.lastFetchedAt > 4000)) {
                    refreshCascade(cascadeId, true, ctx.trajCtx);
                }
                ensureModelCatalog();

                let wrap = panel.querySelector('.gl-cwe-wrap');
                if (!wrap) {
                    wrap = el('div', 'gl-cwe-wrap');
                    panel.appendChild(wrap);
                }
                wrap.textContent = '';

                const hdr = el('div', 'gl-cwe-hdr');
                hdr.appendChild(el('span', 'gl-cwe-title', tr('扩展详情', 'Extended Details')));
                const refBtn = el('button', 'gl-cwe-refresh' + (entry && entry.loading ? ' spinning' : ''));
                refBtn.type = 'button';
                refBtn.title = tr('刷新详情', 'Refresh details');
                refBtn.appendChild(createRefreshSvg());
                refBtn.addEventListener('click', (e) => {
                    e.stopPropagation();
                    if (cascadeId) {
                        refreshCascade(cascadeId, true, ctx.trajCtx);
                    }
                });
                hdr.appendChild(refBtn);
                wrap.appendChild(hdr);

                if (!cascadeId) {
                    wrap.appendChild(el('div', 'gl-cwe-muted-msg', tr('未关联当前会话', 'No active conversation')));
                    return;
                }

                const d = computeDetails(entry, agentState);
                const catalogModel = findCatalogModel(ctx.modelLabel, d.modelDisplayName);

                // 1. Detailed token groups
                if (d.groups.length > 0) {
                    const sec = el('div', 'gl-cwe-sec');
                    sec.appendChild(el('div', 'gl-cwe-sub', tr('上下文构成', 'Context Breakdown')));
                    const denom = d.max > 0 ? d.max : d.groups.reduce((acc, g) => acc + g.tokens, 0);
                    for (let i = 0; i < d.groups.length; i++) {
                        const g = d.groups[i];
                        const pct = denom > 0 ? ((g.tokens / denom) * 100) : 0;
                        const row = el('div', 'gl-cwe-row');
                        row.appendChild(el('span', 'gl-cwe-k', g.label));
                        const val = el('span', 'gl-cwe-v', formatK(g.tokens));
                        val.appendChild(el('span', 'gl-cwe-v-muted', ' (' + pct.toFixed(1).replace(/\.0$/, '') + '%)'));
                        row.appendChild(val);
                        sec.appendChild(row);
                    }
                    wrap.appendChild(sec);
                }

                // 2. Last turn actual API usage
                if (d.actualInput > 0 || d.output > 0) {
                    const sec = el('div', 'gl-cwe-sec');
                    sec.appendChild(el('div', 'gl-cwe-sub', tr('最近轮次实际用量', 'Last Turn API Usage')));

                    const inRow = el('div', 'gl-cwe-row');
                    inRow.appendChild(el('span', 'gl-cwe-k', tr('实际输入 (含缓存)', 'Actual input')));
                    const inVal = el('span', 'gl-cwe-v', formatK(d.actualInput));
                    if (d.cacheRead > 0 && d.actualInput > 0) {
                        const hitPct = Math.round((d.cacheRead / d.actualInput) * 100);
                        inVal.appendChild(el('span', 'gl-cwe-v-muted', ' · ' + tr('缓存 ', 'Cache ') + hitPct + '%'));
                    }
                    inRow.appendChild(inVal);
                    sec.appendChild(inRow);

                    if (d.output > 0 || d.thinking > 0) {
                        const outRow = el('div', 'gl-cwe-row');
                        outRow.appendChild(el('span', 'gl-cwe-k', tr('输出 / 思考', 'Output / Thinking')));
                        const outText = d.thinking > 0
                            ? (formatK(d.output) + ' / ' + formatK(d.thinking))
                            : formatK(d.output);
                        outRow.appendChild(el('span', 'gl-cwe-v', outText));
                        sec.appendChild(outRow);
                    }
                    wrap.appendChild(sec);
                }

                // 3. Model & compaction specs
                const modelName = d.modelDisplayName || ctx.modelLabel || '';
                const cpThreshold = parseNum(catalogModel && catalogModel.checkpointerConfig && catalogModel.checkpointerConfig.maxTokensThreshold);
                const minThink = parseNum(catalogModel && catalogModel.minThinkingBudget);
                const maxThink = parseNum(catalogModel && catalogModel.maxThinkingBudget);
                if (modelName || cpThreshold > 0 || maxThink > 0) {
                    const sec = el('div', 'gl-cwe-sec');
                    sec.appendChild(el('div', 'gl-cwe-sub', tr('模型与压缩参数', 'Model & Compaction')));
                    if (modelName) {
                        const mRow = el('div', 'gl-cwe-row');
                        mRow.appendChild(el('span', 'gl-cwe-k', tr('当前模型', 'Model')));
                        mRow.appendChild(el('span', 'gl-cwe-v', modelName));
                        sec.appendChild(mRow);
                    }
                    if (cpThreshold > 0) {
                        const cRow = el('div', 'gl-cwe-row');
                        cRow.appendChild(el('span', 'gl-cwe-k', tr('压缩阈值', 'Compaction threshold')));
                        cRow.appendChild(el('span', 'gl-cwe-v', formatK(cpThreshold)));
                        sec.appendChild(cRow);
                    }
                    if (maxThink > 0) {
                        const tRow = el('div', 'gl-cwe-row');
                        tRow.appendChild(el('span', 'gl-cwe-k', tr('思考预算', 'Thinking budget')));
                        const tTxt = minThink > 0 ? (formatK(minThink) + ' - ' + formatK(maxThink)) : formatK(maxThink);
                        tRow.appendChild(el('span', 'gl-cwe-v', tTxt));
                        sec.appendChild(tRow);
                    }
                    wrap.appendChild(sec);
                }

                if (entry && entry.error && d.groups.length === 0 && d.actualInput === 0) {
                    wrap.appendChild(el('div', 'gl-cwe-muted-msg', entry.error));
                } else if (entry && entry.loading && d.groups.length === 0 && d.actualInput === 0) {
                    wrap.appendChild(el('div', 'gl-cwe-muted-msg', tr('正在加载详情...', 'Loading details...')));
                }
            }

            function syncPanels() {
                const panels = document.querySelectorAll('[data-testid="context-usage-panel"]');
                if (!enabled) {
                    const wraps = document.querySelectorAll('.gl-cwe-wrap');
                    for (let i = 0; i < wraps.length; i++) wraps[i].remove();
                    return;
                }
                for (let i = 0; i < panels.length; i++) {
                    renderExtendSection(panels[i]);
                }
            }

            function scheduleSync() {
                if (syncRaf) return;
                syncRaf = window.requestAnimationFrame(() => {
                    syncRaf = 0;
                    syncPanels();
                });
            }

            window.__gravitylessContextWindowExtendToggle = function(next) {
                enabled = Boolean(next);
                scheduleSync();
            };

            document.addEventListener('click', (e) => {
                const trigger = e.target && e.target.closest ? e.target.closest('button[data-testid="context-usage-indicator"]') : null;
                if (trigger) {
                    const ctx = readFiberContext(trigger);
                    if (ctx.cascadeId) lastActiveCascadeId = ctx.cascadeId;
                    if (ctx.trajCtx) lastActiveTrajCtx = ctx.trajCtx;
                    scheduleSync();
                    setTimeout(scheduleSync, 60);
                }
            }, true);

            const observer = new MutationObserver(() => {
                if (document.querySelector('[data-testid="context-usage-panel"]')) {
                    scheduleSync();
                }
            });
            if (document.documentElement) {
                observer.observe(document.documentElement, { childList: true, subtree: true });
            }

            ensureModelCatalog();
            scheduleSync();
        }

        function injectContextWindowExtend(wc) {
            if (!theme.contextWindowExtend) return;
            if (!wc || wc.isDestroyed()) return;
            const url = wc.getURL() || '';
            if (!isHubUrl(url)) return;

            const css = buildWidgetCss(!ctx.state.isDarkMode);
            wc.insertCSS(css, { cssOrigin: 'user' }).catch(() => {});

            const script = ';(' + gravitylessContextWindowExtendMain.toString() + ')();';
            wc.executeJavaScript(script).then(() => {
                wc.executeJavaScript('if (window.__gravitylessContextWindowExtendToggle) window.__gravitylessContextWindowExtendToggle(true);').catch(() => {});
            }).catch(() => {});
        }

        ctx.on('hub-did-finish-load', (wc) => {
            injectContextWindowExtend(wc);
        });

        ctx.on('theme-updated', (wc) => {
            injectContextWindowExtend(wc);
        });

        ctx.on('config-updated', (wc) => {
            const isEnabled = Boolean(theme.contextWindowExtend);
            if (isEnabled) {
                injectContextWindowExtend(wc);
            } else if (wc && !wc.isDestroyed() && isHubUrl(wc.getURL() || '')) {
                wc.executeJavaScript('if (window.__gravitylessContextWindowExtendToggle) window.__gravitylessContextWindowExtendToggle(false);').catch(() => {});
            }
        });
    }
};
""";
    }
}
