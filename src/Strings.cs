using System;
using System.Collections.Generic;
using System.Globalization;

namespace PinTop
{
    internal enum UiLanguage
    {
        En,
        Pt,
        Es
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
            }
            catch
            {
                // Fallback to English
            }
            return UiLanguage.En;
        }

        private static string Pick(string en, string pt, string es)
        {
            switch (_current)
            {
                case UiLanguage.Pt: return pt;
                case UiLanguage.Es: return es;
                default: return en;
            }
        }

        // Common / Status
        public static string Disabled { get { return Pick("Disabled", "Desativado", "Desactivado"); } }
        public static string BadgeActive { get { return Pick("ACTIVE", "ATIVO", "ACTIVO"); } }
        public static string BadgeDisabled { get { return Pick("DISABLED", "DESATIVADO", "DESACTIVADO"); } }
        public static string UntitledWindow { get { return Pick("(Untitled window)", "(Janela sem título)", "(Ventana sin título)"); } }

        // Balloon & Notifications
        public static string FirstRunTitle { get { return Pick("PinTop is running", "PinTop está ativo", "PinTop está activo"); } }
        public static string FirstRunBody
        {
            get
            {
                return Pick(
                    "Click the pin icon next to Minimize, right-click any title bar, or press {0} to pin windows.",
                    "Clique no alfinete ao lado de Minimizar, clique direito na barra de título ou pressione {0}.",
                    "Haz clic en el pin junto a Minimizar, clic derecho en la barra de título o presiona {0}.");
            }
        }

        public static string AdminNeededTitle { get { return Pick("Administrator permission required", "Permissão necessária", "Permiso de administrador requerido"); } }
        public static string AdminNeededGenericWindow { get { return Pick("this window", "esta janela", "esta ventana"); } }
        public static string AdminNeededBody
        {
            get
            {
                return Pick(
                    "Could not modify {0} because it is running as Administrator. Use 'Run as Administrator' in the tray menu.",
                    "Não foi possível modificar {0} porque ela está rodando como Administrador. Use 'Executar como Administrador' no menu da bandeja.",
                    "No se pudo modificar {0} porque se ejecuta como Administrador. Usa 'Ejecutar como Administrador' en el menú de la bandeja.");
            }
        }

        // Tray Tooltip & Menu
        public static string TrayActiveTip { get { return Pick("PinTop: ACTIVE ({0})", "PinTop: ATIVO ({0})", "PinTop: ACTIVO ({0})"); } }
        public static string TrayDisabledTip { get { return Pick("PinTop: DISABLED (click to enable)", "PinTop: DESATIVADO (clique para ativar)", "PinTop: DESACTIVADO (clic para activar)"); } }
        public static string MenuEnabled { get { return Pick("Enabled (click to disable)", "Ativado (clique para desativar)", "Activado (clic para desactivar)"); } }
        public static string MenuDisabled { get { return Pick("Disabled (click to enable)", "Desativado (clique para ativar)", "Desactivado (clic para activar)"); } }
        public static string MenuShowPinIcons { get { return Pick("Show pin icon on windows", "Mostrar ícone nas janelas", "Mostrar icono en las ventanas"); } }
        public static string MenuTitleBarRightClick { get { return Pick("Always on Top on title-bar right-click", "Always on Top ao clicar direito na barra", "Always on Top al hacer clic derecho en la barra"); } }
        public static string MenuActiveOnly { get { return Pick("Show icon on active window only", "Mostrar ícone apenas na janela ativa", "Mostrar icono solo en la ventana activa"); } }
        public static string MenuPauseFullscreen { get { return Pick("Pause in games / fullscreen apps", "Pausar em jogos / tela cheia", "Pausar en juegos / pantalla completa"); } }
        public static string MenuGlobalHotkeys { get { return Pick("Global hotkeys ({0} / Ctrl+Alt+P)", "Atalhos globais ({0} / Ctrl+Alt+P)", "Atajos globales ({0} / Ctrl+Alt+P)"); } }
        public static string MenuUnpinAll { get { return Pick("Unpin all windows", "Desafixar todas as janelas", "Desfijar todas las ventanas"); } }
        public static string MenuUnpinAllCount { get { return Pick("Unpin all windows ({0})", "Desafixar todas as janelas ({0})", "Desfijar todas las ventanas ({0})"); } }
        public static string MenuAppRules { get { return Pick("Per-App Rules...", "Regras por Aplicativo...", "Reglas por aplicación..."); } }
        public static string MenuOpenPanel { get { return Pick("Open Control Panel / Set Hotkey...", "Abrir Painel / Definir Atalho...", "Abrir Panel / Definir atajo..."); } }
        public static string MenuLanguage { get { return Pick("Language", "Idioma", "Idioma"); } }
        public static string MenuLangAuto { get { return Pick("Auto (System)", "Automático (Sistema)", "Automático (Sistema)"); } }
        public static string MenuStartWithWindows { get { return Pick("Start with Windows", "Iniciar com o Windows", "Iniciar con Windows"); } }
        public static string MenuRunAsAdmin { get { return Pick("Run as Administrator", "Executar como Administrador", "Ejecutar como Administrador"); } }
        public static string MenuExit { get { return Pick("Exit", "Sair", "Salir"); } }

        // Control Panel (MainForm)
        public static string WindowTitle { get { return "PinTop — Always on Top"; } }
        public static string HeaderSubtitle { get { return Pick("Always on Top + Opacity • Icon, Menu & Hotkeys", "Always on Top + Opacidade • Ícone, Menu e Atalhos", "Always on Top + Opacidad • Icono, Menú y Atajos"); } }
        public static string BtnDisableApp { get { return Pick("Disable PinTop", "Desativar PinTop", "Desactivar PinTop"); } }
        public static string BtnEnableApp { get { return Pick("Enable PinTop", "Ativar PinTop", "Activar PinTop"); } }
        public static string ChkShowPinIcons { get { return Pick("Show pin icon on window title bars", "Mostrar ícone de alfinete na barra de título das janelas", "Mostrar icono de pin en la barra de título"); } }
        public static string ChkActiveWindowOnly { get { return Pick("Show icon on active window only (cleaner look)", "Mostrar ícone apenas na janela ativa (economiza espaço)", "Mostrar icono solo en la ventana activa"); } }
        public static string ChkTitleBarMenu { get { return Pick("Show Always on Top on title-bar right-click (+ Shift for full menu)", "Exibir Always on Top ao clicar direito na barra (+ Shift p/ menu)", "Mostrar Always on Top al clic derecho en barra (+ Shift p/ menú)"); } }
        public static string ChkPauseFullscreen { get { return Pick("Automatically pause in fullscreen games / apps", "Pausar automaticamente em jogos / apps em tela cheia", "Pausar automáticamente en juegos / pantalla completa"); } }
        public static string ChkHotkeys { get { return Pick("Enable global hotkeys (also Ctrl+Alt+P to toggle PinTop)", "Atalhos globais ativos (também Ctrl+Alt+P para ativar/desativar)", "Atajos globales activos (también Ctrl+Alt+P para activar/desactivar)"); } }
        public static string LblPinHotkey { get { return Pick("Pin window hotkey:", "Atalho p/ fixar janela:", "Atajo p/ fijar ventana:"); } }
        public static string BtnSetHotkey { get { return Pick("Set", "Definir", "Definir"); } }
        public static string BtnResetHotkey { get { return Pick("Default", "Padrão", "Predet."); } }
        public static string HotkeyPressPrompt { get { return Pick("Press keys...", "Pressione teclas...", "Pulsa teclas..."); } }
        public static string HotkeyNeedModifier { get { return Pick("Use Ctrl, Alt or Shift", "Use Ctrl, Alt ou Shift", "Usa Ctrl, Alt o Shift"); } }
        public static string ChkStartWithWindows { get { return Pick("Start automatically with Windows", "Iniciar automaticamente com o Windows", "Iniciar automáticamente con Windows"); } }
        public static string LblLanguage { get { return Pick("Language:", "Idioma:", "Idioma:"); } }
        public static string LblTip
        {
            get
            {
                return Pick(
                    "Tip: even with the icon hidden, your hotkey and title-bar right-click stay active.",
                    "Dica: mesmo com o ícone oculto, o atalho e o clique direito na barra seguem funcionando.",
                    "Consejo: incluso con el icono oculto, el atajo y el clic derecho siguen activos.");
            }
        }
        public static string LblPinnedWindows { get { return Pick("Currently pinned windows:", "Janelas fixadas no topo agora:", "Ventanas fijadas arriba ahora:"); } }
        public static string BtnUnpinSelected { get { return Pick("Unpin selected", "Desafixar selecionada", "Desfijar seleccionada"); } }
        public static string BtnUnpinAll { get { return Pick("Unpin all", "Desafixar todas", "Desfijar todas"); } }
        public static string BtnAppRules { get { return Pick("App Rules...", "Regras por App...", "Reglas por App..."); } }
        public static string BtnMinimizeTray { get { return Pick("Minimize to tray", "Minimizar para bandeja", "Minimizar a bandeja"); } }
        public static string BtnRunAsAdmin { get { return Pick("Run as Admin", "Executar como Admin", "Ejecutar como Admin"); } }
        public static string BtnExit { get { return Pick("Exit", "Sair", "Salir"); } }

        // Pin Overlay Tooltip & Wheel Feedback
        public static string OpacityTooltip { get { return Pick("Opacity: {0}%", "Opacidade: {0}%", "Opacidad: {0}%"); } }
        public static string PinHoverTooltipPinned
        {
            get
            {
                return Pick(
                    "Pinned on top{0} • {1}% opacity • Scroll: transparency • Right-click: options",
                    "Fixado no topo{0} • {1}% opacidade • Scroll: transparência • Direito: opções",
                    "Fijado arriba{0} • {1}% opacidad • Scroll: transparencia • Clic derecho: opciones");
            }
        }
        public static string PinHoverTooltipUnpinned
        {
            get
            {
                return Pick(
                    "Pin on top{0} • {1}% opacity • Scroll: transparency • Right-click: options",
                    "Fixar no topo{0} • {1}% opacidade • Scroll: transparência • Direito: opções",
                    "Fijar arriba{0} • {1}% opacidad • Scroll: transparencia • Clic derecho: opciones");
            }
        }

        // TitleBar Quick Bar
        public static string QuickBarPinned { get { return Pick("Pinned on top", "Fixado no topo", "Fijado arriba"); } }
        public static string QuickBarUnpinned { get { return Pick("Always on Top", "Always on Top", "Always on Top"); } }

        // Pin Right-Click Context Menu
        public static string PinMenuUnpin { get { return Pick("Unpin from top (Always on Top)", "Desafixar do topo (Always on Top)", "Desfijar de arriba (Always on Top)"); } }
        public static string PinMenuPin { get { return Pick("Pin on top (Always on Top)", "Fixar no topo (Always on Top)", "Fijar arriba (Always on Top)"); } }
        public static string PinMenuOpacity { get { return Pick("Opacity ({0}%)", "Opacidade ({0}%)", "Opacidad ({0}%)"); } }
        public static string PinMenuOpacityNormal { get { return Pick("100% (Normal)", "100% (Normal)", "100% (Normal)"); } }
        public static string PinMenuAutoPin { get { return Pick("Always pin {0} on open", "Sempre fixar {0} ao abrir", "Fijar siempre {0} al abrir"); } }
        public static string PinMenuAdjustPos { get { return Pick("Adjust position for {0}", "Ajustar posição em {0}", "Ajustar posición en {0}"); } }
        public static string PinMenuAdjustPosVal { get { return Pick("Adjust position for {0} ({1} px)", "Ajustar posição em {0} ({1} px)", "Ajustar posición en {0} ({1} px)"); } }
        public static string PinMenuMoveLeftSmall { get { return Pick("Move 12 px left", "Mover 12 px para a esquerda", "Mover 12 px a la izquierda"); } }
        public static string PinMenuMoveLeftBig { get { return Pick("Move 32 px left", "Mover 32 px para a esquerda", "Mover 32 px a la izquierda"); } }
        public static string PinMenuMoveRightSmall { get { return Pick("Move 12 px right", "Mover 12 px para a direita", "Mover 12 px a la derecha"); } }
        public static string PinMenuResetPos { get { return Pick("Reset default position", "Restaurar posição padrão", "Restaurar posición predeterminada"); } }
        public static string PinMenuHideApp { get { return Pick("Hide PinTop for {0}", "Ocultar PinTop para {0}", "Ocultar PinTop para {0}"); } }

        // AppRulesForm
        public static string RulesTitle { get { return Pick("PinTop — Per-App Rules", "PinTop — Regras por Aplicativo", "PinTop — Reglas por aplicación"); } }
        public static string RulesHint
        {
            get
            {
                return Pick(
                    "Tip: right-click the pin button (or Shift+right-click a title bar) to add per-app rules.",
                    "Dica: clique direito no alfinete (ou Shift+clique direito na barra) para adicionar regras.",
                    "Consejo: clic derecho en el pin (o Shift+clic derecho en la barra) para añadir reglas.");
            }
        }
        public static string RulesExcluded { get { return Pick("Hidden apps (no PinTop icon):", "Apps ocultos (sem botão PinTop):", "Apps ocultas (sin botón PinTop):"); } }
        public static string RulesAutoPin { get { return Pick("Auto-pin on open:", "Sempre fixar no topo ao abrir:", "Fijar automáticamente al abrir:"); } }
        public static string RulesOffsets { get { return Pick("Position offsets (px):", "Ajustes de posição (px):", "Ajustes de posición (px):"); } }
        public static string BtnRemove { get { return Pick("Remove", "Remover", "Eliminar"); } }
        public static string BtnReset { get { return Pick("Reset", "Restaurar", "Restablecer"); } }
        public static string BtnClose { get { return Pick("Close", "Fechar", "Cerrar"); } }
    }
}
