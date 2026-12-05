namespace Gravityless.Core.Services.Patches.Plugins;

/// <summary>
/// Localizes native Electron dialogs, menus, and tray context menus when running in Chinese locale.
/// </summary>
public sealed class DesktopLocalizationPlugin : IPatchPlugin
{
    public string Id => "desktop-i18n";
    public string FileName => "02-desktop-i18n.js";
    public int Order => 20;

    public string BuildScript(PatchContext context)
    {
        return $$"""
{{context.PatchStamp}}
module.exports = {
    id: 'desktop-i18n',
    init: function(ctx) {
        const { electron } = ctx;
        const getLocale = ctx.utils.getLocale || (() => 'zh-CN');
        const getLocaleKey = () => ctx.utils.resolveLocaleKey(getLocale(), !ctx.theme || ctx.theme.rendererTranslation !== false);

        const LABELS = {
            'zh-Hans': { noAgents: '无正在运行的 Agent', agentsRunning: (n) => `${n} 个 Agent 正在运行`, quit: '退出', openPrefix: '打开 ', wsl: '连接到 WSL', reopen: '在本地重新打开', newWin: '新建窗口', docs: '文档', updates: '检查更新', checkingUpdates: '正在检查更新...', downloadingUpdate: '正在下载更新...', restartToUpdate: '重启以更新', stopAllAgents: '停止所有 Agent', reviewInHub: '在 Hub 中查看', actualSize: '实际大小', zoomIn: '放大', zoomOut: '缩小', reload: '重新加载', forceReload: '强制重新加载', toggleDevTools: '切换开发人员工具' },
            'zh-Hant': { noAgents: '無正在執行的 Agent', agentsRunning: (n) => `${n} 個 Agent 正在執行`, quit: '結束', openPrefix: '開啟 ', wsl: '連線到 WSL', reopen: '在本機重新開啟', newWin: '新增視窗', docs: '文件', updates: '檢查更新', checkingUpdates: '正在檢查更新...', downloadingUpdate: '正在下載更新...', restartToUpdate: '重新啟動以更新', stopAllAgents: '停止所有 Agent', reviewInHub: '在 Hub 中檢視', actualSize: '實際大小', zoomIn: '放大', zoomOut: '縮小', reload: '重新載入', forceReload: '強制重新載入', toggleDevTools: '切換開發人員工具' },
            'ja': { noAgents: '実行中のエージェントはありません', agentsRunning: (n) => `${n} 個のエージェントが実行中`, quit: '終了', openPrefix: '開く: ', wsl: 'WSL に接続', reopen: 'ローカルで再度開く', newWin: '新しいウィンドウ', docs: 'ドキュメント', updates: 'アップデートを確認', checkingUpdates: 'アップデートを確認中...', downloadingUpdate: 'アップデートをダウンロード中...', restartToUpdate: '再起動してアップデート', stopAllAgents: 'すべてのエージェントを停止', reviewInHub: 'Hub で確認', actualSize: '実際のサイズ', zoomIn: '拡大', zoomOut: '縮小', reload: '再読み込み', forceReload: '強制再読み込み', toggleDevTools: '開発者ツールを切り替え' },
            'ko': { noAgents: '실행 중인 에이전트 없음', agentsRunning: (n) => `에이전트 ${n}개 실행 중`, quit: '종료', openPrefix: '열기: ', wsl: 'WSL에 연결', reopen: '로컬에서 다시 열기', newWin: '새 창', docs: '문서', updates: '업데이트 확인', checkingUpdates: '업데이트 확인 중...', downloadingUpdate: '업데이트 다운로드 중...', restartToUpdate: '다시 시작하여 업데이트', stopAllAgents: '모든 에이전트 중지', reviewInHub: 'Hub에서 검토', actualSize: '실제 크기', zoomIn: '확대', zoomOut: '축소', reload: '새로 고침', forceReload: '강제 새로 고침', toggleDevTools: '개발자 도구 전환' },
            'fr': { noAgents: 'Aucun agent en cours', agentsRunning: (n) => `${n} agent(s) en cours`, quit: 'Quitter', openPrefix: 'Ouvrir ', wsl: 'Connecter à WSL', reopen: 'Rouvrir localement', newWin: 'Nouvelle fenêtre', docs: 'Documentation', updates: 'Rechercher des mises à jour', checkingUpdates: 'Recherche de mises à jour...', downloadingUpdate: 'Téléchargement de la mise à jour...', restartToUpdate: 'Redémarrer pour mettre à jour', stopAllAgents: 'Arrêter tous les agents', reviewInHub: 'Examiner dans Hub', actualSize: 'Taille réelle', zoomIn: 'Zoom avant', zoomOut: 'Zoom arrière', reload: 'Recharger', forceReload: 'Forcer le rechargement', toggleDevTools: 'Outils de développement' },
            'de': { noAgents: 'Keine aktiven Agenten', agentsRunning: (n) => `${n} Agent(en) aktiv`, quit: 'Beenden', openPrefix: 'Öffnen: ', wsl: 'Mit WSL verbinden', reopen: 'Lokal erneut öffnen', newWin: 'Neues Fenster', docs: 'Dokumentation', updates: 'Nach Updates suchen', checkingUpdates: 'Suche nach Updates...', downloadingUpdate: 'Update wird heruntergeladen...', restartToUpdate: 'Zum Aktualisieren neu starten', stopAllAgents: 'Alle Agenten stoppen', reviewInHub: 'In Hub prüfen', actualSize: 'Tatsächliche Größe', zoomIn: 'Vergrößern', zoomOut: 'Verkleinern', reload: 'Neu laden', forceReload: 'Erzwungenes Neuladen', toggleDevTools: 'Entwicklertools umschalten' },
            'es': { noAgents: 'Sin agentes en ejecución', agentsRunning: (n) => `${n} agente(s) en ejecución`, quit: 'Salir', openPrefix: 'Abrir ', wsl: 'Conectar a WSL', reopen: 'Reabrir localmente', newWin: 'Nueva ventana', docs: 'Documentación', updates: 'Buscar actualizaciones', checkingUpdates: 'Buscando actualizaciones...', downloadingUpdate: 'Descargando actualización...', restartToUpdate: 'Reiniciar para actualizar', stopAllAgents: 'Detener todos los agentes', reviewInHub: 'Revisar en Hub', actualSize: 'Tamaño real', zoomIn: 'Acercar', zoomOut: 'Alejar', reload: 'Recargar', forceReload: 'Forzar recarga', toggleDevTools: 'Alternar herramientas de desarrollo' }
        };

        const DIALOGS = {
            'zh-Hans': { cancel: '取消', quit: '退出', confirmTitle: '确认退出', confirmMsg: '确定要退出吗？', confirmDetail: '可能仍有 Agent 或后台任务正在运行。', wslTitle: '未找到 WSL 发行版', wslMsg: (d) => `WSL 发行版 "${d}" 已不再安装。`, wslDetail: '已改为在 Windows 本地打开 Antigravity。', wslFailTitle: 'WSL 环境配置失败', wslFailPrefix: '向 WSL 发行版安装服务端失败 ', updateCheckTitle: '检查更新', noUpdatesMsg: '暂无可用更新', noUpdatesDetail: '您当前已是最新版本。' },
            'zh-Hant': { cancel: '取消', quit: '結束', confirmTitle: '確認結束', confirmMsg: '確定要結束嗎？', confirmDetail: '可能仍有 Agent 或背景工作正在執行。', wslTitle: '找不到 WSL 發行版', wslMsg: (d) => `WSL 發行版 "${d}" 已不再安裝。`, wslDetail: '已改為在 Windows 本機開啟 Antigravity。', wslFailTitle: 'WSL 環境設定失敗', wslFailPrefix: '向 WSL 發行版安裝伺服器失敗 ', updateCheckTitle: '檢查更新', noUpdatesMsg: '目前沒有可用的更新', noUpdatesDetail: '您目前已是最新版本。' },
            'ja': { cancel: 'キャンセル', quit: '終了', confirmTitle: '終了の確認', confirmMsg: '終了してもよろしいですか？', confirmDetail: 'エージェントまたはバックグラウンドタスクが実行中の可能性があります。', wslTitle: 'WSL ディストリビューションが見つかりません', wslMsg: (d) => `WSL ディストリビューション "${d}" はインストールされていません。`, wslDetail: '代わりに Windows ローカルで Antigravity を開きました。', wslFailTitle: 'WSL セットアップ失敗', wslFailPrefix: 'WSL ディストリビューションへのサーバーインストールに失敗しました: ', updateCheckTitle: 'アップデートを確認', noUpdatesMsg: '利用可能なアップデートはありません', noUpdatesDetail: 'すでに最新バージョンを使用しています。' },
            'ko': { cancel: '취소', quit: '종료', confirmTitle: '종료 확인', confirmMsg: '종료하시겠습니까?', confirmDetail: '에이전트나 백그라운드 작업이 아직 실행 중일 수 있습니다.', wslTitle: 'WSL 배포판을 찾을 수 없음', wslMsg: (d) => `WSL 배포판 "${d}"이(가) 더 이상 설치되어 있지 않습니다.`, wslDetail: '대신 Windows 로컬에서 Antigravity를 열었습니다.', wslFailTitle: 'WSL 설정 실패', wslFailPrefix: 'WSL 배포판에 서버를 설치하지 못했습니다: ', updateCheckTitle: '업데이트 확인', noUpdatesMsg: '사용 가능한 업데이트가 없습니다', noUpdatesDetail: '이미 최신 버전을 사용 중입니다.' },
            'fr': { cancel: 'Annuler', quit: 'Quitter', confirmTitle: 'Confirmer la fermeture', confirmMsg: 'Voulez-vous vraiment quitter ?', confirmDetail: 'Des agents ou tâches en arrière-plan peuvent encore être actifs.', wslTitle: 'Distribution WSL introuvable', wslMsg: (d) => `La distribution WSL "${d}" n'est plus installée.`, wslDetail: 'Antigravity a été ouvert localement sous Windows à la place.', wslFailTitle: 'Échec de la configuration WSL', wslFailPrefix: 'Échec de l\'installation du serveur dans WSL ', updateCheckTitle: 'Rechercher des mises à jour', noUpdatesMsg: 'Aucune mise à jour disponible', noUpdatesDetail: 'Vous utilisez déjà la dernière version.' },
            'de': { cancel: 'Abbrechen', quit: 'Beenden', confirmTitle: 'Beenden bestätigen', confirmMsg: 'Möchten Sie wirklich beenden?', confirmDetail: 'Möglicherweise laufen noch Agenten oder Hintergrundaufgaben.', wslTitle: 'WSL-Distribution nicht gefunden', wslMsg: (d) => `Die WSL-Distribution "${d}" ist nicht mehr installiert.`, wslDetail: 'Antigravity wurde stattdessen lokal unter Windows geöffnet.', wslFailTitle: 'WSL-Einrichtung fehlgeschlagen', wslFailPrefix: 'Serverinstallation in WSL fehlgeschlagen: ', updateCheckTitle: 'Nach Updates suchen', noUpdatesMsg: 'Keine Updates verfügbar', noUpdatesDetail: 'Sie verwenden bereits die neueste Version.' },
            'es': { cancel: 'Cancelar', quit: 'Salir', confirmTitle: 'Confirmar salida', confirmMsg: '¿Seguro que quieres salir?', confirmDetail: 'Es posible que sigan activos agentes o tareas en segundo plano.', wslTitle: 'Distribución WSL no encontrada', wslMsg: (d) => `La distribución WSL "${d}" ya no está instalada.`, wslDetail: 'Se abrió Antigravity localmente en Windows en su lugar.', wslFailTitle: 'Error al configurar WSL', wslFailPrefix: 'No se pudo instalar el servidor en WSL ', updateCheckTitle: 'Buscar actualizaciones', noUpdatesMsg: 'No hay actualizaciones disponibles', noUpdatesDetail: 'Ya tienes la última versión.' }
        };

        function getAppDisplayName() {
            return (electron.app && typeof electron.app.getName === 'function') ? electron.app.getName() : 'Antigravity';
        }

        function translateDesktopLabel(label, appName) {
            if (typeof label !== 'string' || !label) return label;
            const t = LABELS[getLocaleKey()];
            if (!t) return label;
            if (label === 'No agents running') return t.noAgents;
            const countMatch = label.match(/^(\d+)\s+agents?\s+running$/i);
            if (countMatch) return t.agentsRunning(countMatch[1]);
            if (label === 'Quit') return t.quit;
            if (label.startsWith('Open ') || label.startsWith(`Open ${appName}`)) {
                return `${t.openPrefix}${label.slice(5)}`;
            }
            if (label === 'Connect to WSL') return t.wsl;
            if (label === 'Reopen Locally') return t.reopen;
            if (label === 'New Window') return t.newWin;
            if (label === 'Docs') return t.docs;
            if (label === 'Check for Updates') return t.updates;
            if (label === 'Checking for Updates...') return t.checkingUpdates;
            if (label === 'Downloading Update...') return t.downloadingUpdate;
            if (label === 'Restart to Update') return t.restartToUpdate;
            if (label === 'Stop all agents') return t.stopAllAgents;
            if (label === 'Review in Hub') return t.reviewInHub;
            if (label === 'Actual Size') return t.actualSize;
            if (label === 'Zoom In') return t.zoomIn;
            if (label === 'Zoom Out') return t.zoomOut;
            if (label === 'Reload') return t.reload;
            if (label === 'Force Reload') return t.forceReload;
            if (label === 'Toggle Developer Tools') return t.toggleDevTools;
            return label;
        }

        if (electron.dialog) {
            function localizeDialogOptions(opts) {
                const t = DIALOGS[getLocaleKey()];
                if (!t || !opts || typeof opts !== 'object') return opts;
                if (opts.title === 'Confirm Quit' || (opts.message && String(opts.message).includes('Are you sure you want to quit'))) {
                    return Object.assign({}, opts, {
                        type: opts.type || 'question',
                        buttons: [t.cancel, t.quit],
                        defaultId: 1,
                        cancelId: 0,
                        title: t.confirmTitle,
                        message: t.confirmMsg,
                        detail: t.confirmDetail
                    });
                }
                if (opts.title === 'Check for Updates' || opts.message === 'No updates available') {
                    return Object.assign({}, opts, {
                        title: opts.title === 'Check for Updates' ? t.updateCheckTitle : opts.title,
                        message: opts.message === 'No updates available' ? t.noUpdatesMsg : opts.message,
                        detail: (opts.detail && String(opts.detail).includes('latest version')) ? t.noUpdatesDetail : opts.detail
                    });
                }
                if (opts.title === 'WSL distro not found') {
                    const detail = (opts.detail && String(opts.detail).includes('opened on Windows instead'))
                        ? t.wslDetail
                        : opts.detail;
                    const msgMatch = typeof opts.message === 'string' && opts.message.match(/^The WSL distro "(.+)" is no longer installed\.$/);
                    return Object.assign({}, opts, {
                        title: t.wslTitle,
                        message: msgMatch ? t.wslMsg(msgMatch[1]) : opts.message,
                        detail
                    });
                }
                return opts;
            }

            const origShowBox = electron.dialog.showMessageBox;
            electron.dialog.showMessageBox = function() {
                if (arguments.length === 1) {
                    arguments[0] = localizeDialogOptions(arguments[0]);
                } else if (arguments.length >= 2) {
                    arguments[1] = localizeDialogOptions(arguments[1]);
                }
                return origShowBox.apply(this, arguments);
            };

            const origShowBoxSync = electron.dialog.showMessageBoxSync;
            if (typeof origShowBoxSync === 'function') {
                electron.dialog.showMessageBoxSync = function() {
                    if (arguments.length === 1) {
                        arguments[0] = localizeDialogOptions(arguments[0]);
                    } else if (arguments.length >= 2) {
                        arguments[1] = localizeDialogOptions(arguments[1]);
                    }
                    return origShowBoxSync.apply(this, arguments);
                };
            }

            const origShowErrorBox = electron.dialog.showErrorBox;
            if (typeof origShowErrorBox === 'function') {
                electron.dialog.showErrorBox = function(title, content) {
                    const t = DIALOGS[getLocaleKey()];
                    if (t && title === 'WSL setup failed') {
                        title = t.wslFailTitle;
                        if (typeof content === 'string' && content.startsWith('Failed to install the server into WSL distro ')) {
                            content = content.replace('Failed to install the server into WSL distro ', t.wslFailPrefix);
                        }
                    }
                    return origShowErrorBox.call(this, title, content);
                };
            }
        }

        function localizeMenuItems(items, appName) {
            if (!Array.isArray(items)) return;
            for (const item of items) {
                if (!item || typeof item !== 'object') continue;
                if (typeof item.label === 'string') {
                    const next = translateDesktopLabel(item.label, appName);
                    if (next !== item.label) {
                        try { item.label = next; } catch (_) {}
                    }
                }
                if (Array.isArray(item.submenu)) {
                    localizeMenuItems(item.submenu, appName);
                } else if (item.submenu && Array.isArray(item.submenu.items)) {
                    localizeMenuItems(item.submenu.items, appName);
                }
            }
        }

        function localizeTrayItems(items) {
            if (getLocaleKey() === 'en' || !Array.isArray(items)) return;
            localizeMenuItems(items, getAppDisplayName());
        }

        if (electron.Menu && typeof electron.Menu.buildFromTemplate === 'function') {
            const origBuild = electron.Menu.buildFromTemplate;
            electron.Menu.buildFromTemplate = function(template) {
                if (getLocaleKey() !== 'en' && Array.isArray(template)) {
                    localizeMenuItems(template, getAppDisplayName());
                }
                return origBuild.call(this, template);
            };
        }

        if (typeof electron.MenuItem === 'function') {
            const OrigMenuItem = electron.MenuItem;
            function PatchedMenuItem(opts) {
                if (!(this instanceof PatchedMenuItem)) {
                    return new PatchedMenuItem(opts);
                }
                if (getLocaleKey() !== 'en' && opts && typeof opts === 'object' && typeof opts.label === 'string') {
                    opts = Object.assign({}, opts, { label: translateDesktopLabel(opts.label, getAppDisplayName()) });
                }
                return new OrigMenuItem(opts);
            }
            Object.setPrototypeOf(PatchedMenuItem, OrigMenuItem);
            PatchedMenuItem.prototype = OrigMenuItem.prototype;
            electron.MenuItem = PatchedMenuItem;
        }

        if (electron.Tray && electron.Tray.prototype && typeof electron.Tray.prototype.setContextMenu === 'function') {
            const origSetContextMenu = electron.Tray.prototype.setContextMenu;
            electron.Tray.prototype.setContextMenu = function(menu) {
                if (menu && Array.isArray(menu.items)) {
                    localizeTrayItems(menu.items);
                }
                return origSetContextMenu.call(this, menu);
            };
        }
    }
};
""";
    }
}
