using System;
using System.Collections.Generic;
using System.Globalization;

namespace PinTop
{
    internal enum UiLanguage
    {
        En,
        Pt,
        Es,
        ZhCn
    }

    internal static class Strings
    {
        private static UiLanguage _current = DetectSystemLanguage();

        public static UiLanguage Current
        {
            get { return _current; }
        }

        public static void ApplyLanguage(string settingCode)
        {
            if (string.Equals(settingCode, "pt", StringComparison.OrdinalIgnoreCase))
            {
                _current = UiLanguage.Pt;
            }
            else if (string.Equals(settingCode, "es", StringComparison.OrdinalIgnoreCase))
            {
                _current = UiLanguage.Es;
            }
            else if (string.Equals(settingCode, "en", StringComparison.OrdinalIgnoreCase))
            {
                _current = UiLanguage.En;
            }
            else if (string.Equals(settingCode, "zh-cn", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(settingCode, "zh", StringComparison.OrdinalIgnoreCase))
            {
                _current = UiLanguage.ZhCn;
            }
            else
            {
                _current = DetectSystemLanguage();
            }
        }

        public static UiLanguage DetectSystemLanguage()
        {
            try
            {
                string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                if (string.Equals(iso, "pt", StringComparison.OrdinalIgnoreCase)) return UiLanguage.Pt;
                if (string.Equals(iso, "es", StringComparison.OrdinalIgnoreCase)) return UiLanguage.Es;
                // Simplified Chinese only: "zh" alone would also match Traditional (zh-TW/zh-HK/zh-MO),
                // which falls back to English instead of getting Simplified strings.
                string cultureName = CultureInfo.CurrentUICulture.Name;
                if (string.Equals(cultureName, "zh-CN", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cultureName, "zh-SG", StringComparison.OrdinalIgnoreCase) ||
                    cultureName.StartsWith("zh-Hans", StringComparison.OrdinalIgnoreCase))
                {
                    return UiLanguage.ZhCn;
                }
            }
            catch
            {
                // Fallback to English
            }
            return UiLanguage.En;
        }

        private static string Pick(string en, string pt, string es, string zhCn)
        {
            switch (_current)
            {
                case UiLanguage.Pt: return pt;
                case UiLanguage.Es: return es;
                case UiLanguage.ZhCn: return zhCn;
                default: return en;
            }
        }

        // Common / Status
        public static string Disabled { get { return Pick("Disabled", "Desativado", "Desactivado", "已禁用"); } }
        public static string BadgeActive { get { return Pick("ACTIVE", "ATIVO", "ACTIVO", "已启用"); } }
        public static string BadgeDisabled { get { return Pick("DISABLED", "DESATIVADO", "DESACTIVADO", "已禁用"); } }
        public static string UntitledWindow { get { return Pick("(Untitled window)", "(Janela sem título)", "(Ventana sin título)", "（无标题窗口）"); } }

        // Balloon & Notifications
        public static string FirstRunTitle { get { return Pick("PinTop is running", "PinTop está ativo", "PinTop está activo", "PinTop 正在运行"); } }
        public static string FirstRunBody
        {
            get
            {
                return Pick(
                    "Click the pin icon next to Minimize, right-click any title bar, or press {0} to pin windows.",
                    "Clique no alfinete ao lado de Minimizar, clique direito na barra de título ou pressione {0}.",
                    "Haz clic en el pin junto a Minimizar, clic derecho en la barra de título o presiona {0}.",
                    "单击“最小化”按钮旁的图钉图标、右键单击任意标题栏，或按 {0} 即可将窗口置顶。");
            }
        }

        public static string AdminNeededTitle { get { return Pick("Administrator permission required", "Permissão necessária", "Permiso de administrador requerido", "需要管理员权限"); } }
        public static string AdminNeededGenericWindow { get { return Pick("this window", "esta janela", "esta ventana", "此窗口"); } }
        public static string AdminNeededBody
        {
            get
            {
                return Pick(
                    "Could not modify {0} because it is running as Administrator. Use 'Run as Administrator' in the tray menu.",
                    "Não foi possível modificar {0} porque ela está rodando como Administrador. Use 'Executar como Administrador' no menu da bandeja.",
                    "No se pudo modificar {0} porque se ejecuta como Administrador. Usa 'Ejecutar como Administrador' en el menú de la bandeja.",
                    "无法修改 {0}，因为它正以管理员身份运行。请在托盘菜单中选择“以管理员身份运行”。");
            }
        }

        // Tray Tooltip & Menu
        public static string TrayActiveTip { get { return Pick("PinTop: ACTIVE ({0})", "PinTop: ATIVO ({0})", "PinTop: ACTIVO ({0})", "PinTop：已启用（{0}）"); } }
        public static string TrayDisabledTip { get { return Pick("PinTop: DISABLED (click to enable)", "PinTop: DESATIVADO (clique para ativar)", "PinTop: DESACTIVADO (clic para activar)", "PinTop：已禁用（单击以启用）"); } }
        public static string MenuEnabled { get { return Pick("Enabled (click to disable)", "Ativado (clique para desativar)", "Activado (clic para desactivar)", "已启用（单击以禁用）"); } }
        public static string MenuDisabled { get { return Pick("Disabled (click to enable)", "Desativado (clique para ativar)", "Desactivado (clic para activar)", "已禁用（单击以启用）"); } }
        public static string MenuShowPinIcons { get { return Pick("Show pin icon on windows", "Mostrar ícone nas janelas", "Mostrar icono en las ventanas", "在窗口上显示图钉图标"); } }
        public static string MenuTitleBarRightClick { get { return Pick("Always on Top on title-bar right-click", "Always on Top ao clicar direito na barra", "Always on Top al hacer clic derecho en la barra", "右键单击标题栏时显示“始终置顶”"); } }
        public static string MenuActiveOnly { get { return Pick("Show icon on active window only", "Mostrar ícone apenas na janela ativa", "Mostrar icono solo en la ventana activa", "仅在活动窗口上显示图标"); } }
        public static string MenuPauseFullscreen { get { return Pick("Pause in games / fullscreen apps", "Pausar em jogos / tela cheia", "Pausar en juegos / pantalla completa", "在游戏/全屏应用中暂停"); } }
        public static string MenuGlobalHotkeys { get { return Pick("Global hotkeys ({0} / Ctrl+Alt+P)", "Atalhos globais ({0} / Ctrl+Alt+P)", "Atajos globales ({0} / Ctrl+Alt+P)", "全局快捷键（{0} / Ctrl+Alt+P）"); } }
        public static string MenuUnpinAll { get { return Pick("Unpin all windows", "Desafixar todas as janelas", "Desfijar todas las ventanas", "取消置顶所有窗口"); } }
        public static string MenuUnpinAllCount { get { return Pick("Unpin all windows ({0})", "Desafixar todas as janelas ({0})", "Desfijar todas las ventanas ({0})", "取消置顶所有窗口（{0}）"); } }
        public static string MenuAppRules { get { return Pick("Per-App Rules...", "Regras por Aplicativo...", "Reglas por aplicación...", "按应用设置规则..."); } }
        public static string MenuOpenPanel { get { return Pick("Open Control Panel / Set Hotkey...", "Abrir Painel / Definir Atalho...", "Abrir Panel / Definir atajo...", "打开面板 / 设置快捷键..."); } }
        public static string MenuLanguage { get { return Pick("Language", "Idioma", "Idioma", "语言"); } }
        public static string MenuLangAuto { get { return Pick("Auto (System)", "Automático (Sistema)", "Automático (Sistema)", "自动（系统）"); } }
        public static string MenuStartWithWindows { get { return Pick("Start with Windows", "Iniciar com o Windows", "Iniciar con Windows", "随 Windows 启动"); } }
        public static string MenuRunAsAdmin { get { return Pick("Run as Administrator", "Executar como Administrador", "Ejecutar como Administrador", "以管理员身份运行"); } }
        public static string MenuExit { get { return Pick("Exit", "Sair", "Salir", "退出"); } }

        // Control Panel (MainForm)
        public static string WindowTitle { get { return _current == UiLanguage.ZhCn ? "PinTop — 始终置顶" : "PinTop — Always on Top"; } }
        public static string HeaderSubtitle { get { return Pick("Always on Top + Opacity • Icon, Menu & Hotkeys", "Always on Top + Opacidade • Ícone, Menu e Atalhos", "Always on Top + Opacidad • Icono, Menú y Atajos", "始终置顶 + 不透明度 • 图标、菜单与快捷键"); } }
        public static string BtnDisableApp { get { return Pick("Disable PinTop", "Desativar PinTop", "Desactivar PinTop", "禁用 PinTop"); } }
        public static string BtnEnableApp { get { return Pick("Enable PinTop", "Ativar PinTop", "Activar PinTop", "启用 PinTop"); } }
        public static string ChkShowPinIcons { get { return Pick("Show pin icon on window title bars", "Mostrar ícone de alfinete na barra de título das janelas", "Mostrar icono de pin en la barra de título", "在窗口标题栏上显示图钉图标"); } }
        public static string ChkActiveWindowOnly { get { return Pick("Show icon on active window only (cleaner look)", "Mostrar ícone apenas na janela ativa (economiza espaço)", "Mostrar icono solo en la ventana activa", "仅在活动窗口上显示图标（界面更简洁）"); } }
        public static string ChkTitleBarMenu { get { return Pick("Show Always on Top on title-bar right-click (+ Shift for full menu)", "Exibir Always on Top ao clicar direito na barra (+ Shift p/ menu)", "Mostrar Always on Top al clic derecho en barra (+ Shift p/ menú)", "在标题栏右键菜单中显示“始终置顶”（+ Shift 显示完整菜单）"); } }
        public static string ChkPauseFullscreen { get { return Pick("Automatically pause in fullscreen games / apps", "Pausar automaticamente em jogos / apps em tela cheia", "Pausar automáticamente en juegos / pantalla completa", "在全屏游戏/应用中自动暂停"); } }
        public static string ChkHotkeys { get { return Pick("Enable global hotkeys (also Ctrl+Alt+P to toggle PinTop)", "Atalhos globais ativos (também Ctrl+Alt+P para ativar/desativar)", "Atajos globales activos (también Ctrl+Alt+P para activar/desactivar)", "启用全局快捷键（也可按 Ctrl+Alt+P 启用/禁用 PinTop）"); } }
        public static string LblPinHotkey { get { return Pick("Pin window hotkey:", "Atalho p/ fixar janela:", "Atajo p/ fijar ventana:", "置顶窗口快捷键："); } }
        public static string BtnSetHotkey { get { return Pick("Set", "Definir", "Definir", "设置"); } }
        public static string BtnResetHotkey { get { return Pick("Default", "Padrão", "Predet.", "默认"); } }
        public static string HotkeyPressPrompt { get { return Pick("Press keys...", "Pressione teclas...", "Pulsa teclas...", "请按下按键..."); } }
        public static string HotkeyNeedModifier { get { return Pick("Use Ctrl, Alt or Shift", "Use Ctrl, Alt ou Shift", "Usa Ctrl, Alt o Shift", "请使用 Ctrl、Alt 或 Shift"); } }
        public static string ChkStartWithWindows { get { return Pick("Start automatically with Windows", "Iniciar automaticamente com o Windows", "Iniciar automáticamente con Windows", "随 Windows 自动启动"); } }
        public static string LblLanguage { get { return Pick("Language:", "Idioma:", "Idioma:", "语言："); } }
        public static string LblTip
        {
            get
            {
                return Pick(
                    "Tip: even with the icon hidden, your hotkey and title-bar right-click stay active.",
                    "Dica: mesmo com o ícone oculto, o atalho e o clique direito na barra seguem funcionando.",
                    "Consejo: incluso con el icono oculto, el atajo y el clic derecho siguen activos.",
                    "提示：即使图标已隐藏，快捷键和标题栏右键单击功能仍可使用。");
            }
        }
        public static string LblPinnedWindows { get { return Pick("Currently pinned windows:", "Janelas fixadas no topo agora:", "Ventanas fijadas arriba ahora:", "当前已置顶的窗口："); } }
        public static string BtnUnpinSelected { get { return Pick("Unpin selected", "Desafixar selecionada", "Desfijar seleccionada", "取消置顶所选窗口"); } }
        public static string BtnUnpinAll { get { return Pick("Unpin all", "Desafixar todas", "Desfijar todas", "全部取消置顶"); } }
        public static string BtnAppRules { get { return Pick("App Rules...", "Regras por App...", "Reglas por App...", "应用规则..."); } }
        public static string BtnMinimizeTray { get { return Pick("Minimize to tray", "Minimizar para bandeja", "Minimizar a bandeja", "最小化到托盘"); } }
        public static string BtnRunAsAdmin { get { return Pick("Run as Admin", "Executar como Admin", "Ejecutar como Admin", "以管理员身份运行"); } }
        public static string BtnExit { get { return Pick("Exit", "Sair", "Salir", "退出"); } }

        // Pin Overlay Tooltip & Wheel Feedback
        public static string OpacityTooltip { get { return Pick("Opacity: {0}%", "Opacidade: {0}%", "Opacidad: {0}%", "不透明度：{0}%"); } }
        public static string PinHoverTooltipPinned
        {
            get
            {
                return Pick(
                    "Pinned on top{0} • {1}% opacity • Scroll: transparency • Right-click: options",
                    "Fixado no topo{0} • {1}% opacidade • Scroll: transparência • Direito: opções",
                    "Fijado arriba{0} • {1}% opacidad • Scroll: transparencia • Clic derecho: opciones",
                    "已置顶{0} • {1}% 不透明度 • 滚动：调整透明度 • 右键单击：选项");
            }
        }
        public static string PinHoverTooltipUnpinned
        {
            get
            {
                return Pick(
                    "Pin on top{0} • {1}% opacity • Scroll: transparency • Right-click: options",
                    "Fixar no topo{0} • {1}% opacidade • Scroll: transparência • Direito: opções",
                    "Fijar arriba{0} • {1}% opacidad • Scroll: transparencia • Clic derecho: opciones",
                    "置顶{0} • {1}% 不透明度 • 滚动：调整透明度 • 右键单击：选项");
            }
        }

        // TitleBar Quick Bar
        public static string QuickBarPinned { get { return Pick("Pinned on top", "Fixado no topo", "Fijado arriba", "已置顶"); } }
        public static string QuickBarUnpinned { get { return Pick("Always on Top", "Always on Top", "Always on Top", "始终置顶"); } }

        // Pin Right-Click Context Menu
        public static string PinMenuUnpin { get { return Pick("Unpin from top (Always on Top)", "Desafixar do topo (Always on Top)", "Desfijar de arriba (Always on Top)", "取消始终置顶"); } }
        public static string PinMenuPin { get { return Pick("Pin on top (Always on Top)", "Fixar no topo (Always on Top)", "Fijar arriba (Always on Top)", "始终置顶"); } }
        public static string PinMenuOpacity { get { return Pick("Opacity ({0}%)", "Opacidade ({0}%)", "Opacidad ({0}%)", "不透明度（{0}%）"); } }
        public static string PinMenuOpacityNormal { get { return Pick("100% (Normal)", "100% (Normal)", "100% (Normal)", "100%（正常）"); } }
        public static string PinMenuAutoPin { get { return Pick("Always pin {0} on open", "Sempre fixar {0} ao abrir", "Fijar siempre {0} al abrir", "每次打开 {0} 时都将其置顶"); } }
        public static string PinMenuAdjustPos { get { return Pick("Adjust position for {0}", "Ajustar posição em {0}", "Ajustar posición en {0}", "调整 {0} 的位置"); } }
        public static string PinMenuAdjustPosVal { get { return Pick("Adjust position for {0} ({1} px)", "Ajustar posição em {0} ({1} px)", "Ajustar posición en {0} ({1} px)", "调整 {0} 的位置（{1} px）"); } }
        public static string PinMenuMoveLeftSmall { get { return Pick("Move 12 px left", "Mover 12 px para a esquerda", "Mover 12 px a la izquierda", "向左移动 12 px"); } }
        public static string PinMenuMoveLeftBig { get { return Pick("Move 32 px left", "Mover 32 px para a esquerda", "Mover 32 px a la izquierda", "向左移动 32 px"); } }
        public static string PinMenuMoveRightSmall { get { return Pick("Move 12 px right", "Mover 12 px para a direita", "Mover 12 px a la derecha", "向右移动 12 px"); } }
        public static string PinMenuResetPos { get { return Pick("Reset default position", "Restaurar posição padrão", "Restaurar posición predeterminada", "重置为默认位置"); } }
        public static string PinMenuHideApp { get { return Pick("Hide PinTop for {0}", "Ocultar PinTop para {0}", "Ocultar PinTop para {0}", "不在 {0} 中显示 PinTop"); } }

        // AppRulesForm
        public static string RulesTitle { get { return Pick("PinTop — Per-App Rules", "PinTop — Regras por Aplicativo", "PinTop — Reglas por aplicación", "PinTop — 按应用设置规则"); } }
        public static string RulesHint
        {
            get
            {
                return Pick(
                    "Tip: right-click the pin button (or Shift+right-click a title bar) to add per-app rules.",
                    "Dica: clique direito no alfinete (ou Shift+clique direito na barra) para adicionar regras.",
                    "Consejo: clic derecho en el pin (o Shift+clic derecho en la barra) para añadir reglas.",
                    "提示：右键单击图钉按钮（或 Shift+右键单击标题栏）即可添加按应用设置的规则。");
            }
        }
        public static string RulesExcluded { get { return Pick("Hidden apps (no PinTop icon):", "Apps ocultos (sem botão PinTop):", "Apps ocultas (sin botón PinTop):", "已隐藏的应用（不显示 PinTop 图标）："); } }
        public static string RulesAutoPin { get { return Pick("Auto-pin on open:", "Sempre fixar no topo ao abrir:", "Fijar automáticamente al abrir:", "打开时自动置顶："); } }
        public static string RulesOffsets { get { return Pick("Position offsets (px):", "Ajustes de posição (px):", "Ajustes de posición (px):", "位置偏移（px）："); } }
        public static string BtnRemove { get { return Pick("Remove", "Remover", "Eliminar", "移除"); } }
        public static string BtnReset { get { return Pick("Reset", "Restaurar", "Restablecer", "重置"); } }
        public static string BtnClose { get { return Pick("Close", "Fechar", "Cerrar", "关闭"); } }
    }
}
