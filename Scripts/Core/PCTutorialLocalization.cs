using System.Collections.Generic;

namespace SilentHillPort.Core
{
    // PC-authored text. Do not modify external language banks or script operands.
    internal static class PCTutorialLocalization
    {
        private static readonly Dictionary<string, string[]> Orphan1 = new Dictionary<string, string[]>
        {
            { "en", new[]
                {
                    "Click menu buttons with the mouse. Click Continue or press {Continue} to advance messages. {Back} skips permitted scenes or opens the pause menu. Change keys in Options > Controls.",
                    "Click an object and choose the eye to examine it. You can also hover over it and press {Eye}.",
                    "Choose the hand to interact with objects or open doors, or hover and press {Hand}.",
                    "Choose the mouth to talk or taste, or hover and press {Mouth}.",
                    "Click the inventory icon or press {Inventory}. Select an item with the mouse or direction keys; {Confirm} examines it. Choose the inventory interaction ({ItemInteraction}) on an object, then select an item and click Use or press {EquipOrUse}. Open the map with {Map}.",
                    "Click the forward arrow or press {Up} to move forward when available.",
                    "Click the right arrow or press {Right} to move right when available.",
                    "Click the left arrow or press {Left} to move left when available.",
                    "Click the back arrow or press {Down} to return when available. Use X or {Back} to leave close-up views.",
                    "Click the gun button or press {EquipOrUse} to equip or holster the handgun during combat.",
                    "Aim with the mouse. A red crosshair indicates a target. Left-click to fire. Click the ammo display or press {Reload} to reload with reserve ammunition.",
                    "Click the first aid kit button or press {FirstAid} to heal when a kit is available.",
                } },
            { "de", new[]
                {
                    "Klicke auf Menüschaltflächen. Weiter oder {Continue} zeigt die nächste Nachricht. {Back} überspringt erlaubte Szenen oder öffnet die Pause. Tasten ändern: Optionen > Steuerung.",
                    "Wähle das Auge, um ein Objekt zu untersuchen, oder zeige darauf und drücke {Eye}.",
                    "Wähle die Hand, um Objekte zu benutzen oder Türen zu öffnen, oder zeige darauf und drücke {Hand}.",
                    "Wähle den Mund, um zu sprechen oder zu kosten, oder zeige darauf und drücke {Mouth}.",
                    "Öffne das Inventar per Mausklick oder {Inventory}. Wähle einen Gegenstand mit Maus oder Richtungstasten; {Confirm} untersucht ihn. Wähle Inventar ({ItemInteraction}) am Objekt und dann Benutzen oder {EquipOrUse}. Karte: {Map}.",
                    "Klicke auf den Vorwärtspfeil oder drücke {Up}, wenn der Weg frei ist.",
                    "Klicke auf den Rechtspfeil oder drücke {Right}, wenn der Weg frei ist.",
                    "Klicke auf den Linkspfeil oder drücke {Left}, wenn der Weg frei ist.",
                    "Klicke auf den Rückwärtspfeil oder drücke {Down}, wenn verfügbar. X oder {Back} schließt Detailansichten.",
                    "Klicke im Kampf auf die Waffenschaltfläche oder drücke {EquipOrUse}, um die Pistole zu ziehen oder wegzustecken.",
                    "Ziele mit der Maus. Ein rotes Fadenkreuz zeigt ein Ziel an. Linksklick feuert. Klicke auf die Munition oder drücke {Reload}, um mit Reservemunition nachzuladen.",
                    "Klicke auf Erste Hilfe oder drücke {FirstAid}, wenn ein Set verfügbar ist.",
                } },
            { "es", new[]
                {
                    "Haz clic en los botones. Continuar o {Continue} avanza los mensajes. {Back} salta escenas permitidas o abre la pausa. Cambia las teclas en Opciones > Controles.",
                    "Elige el ojo para examinar un objeto, o apunta a él y pulsa {Eye}.",
                    "Elige la mano para interactuar o abrir puertas, o apunta y pulsa {Hand}.",
                    "Elige la boca para hablar o probar, o apunta y pulsa {Mouth}.",
                    "Abre el inventario con el icono o {Inventory}. Elige un objeto con el ratón o las teclas de dirección; {Confirm} lo examina. Elige Inventario ({ItemInteraction}) sobre un objeto y luego Usar o {EquipOrUse}. Mapa: {Map}.",
                    "Haz clic en la flecha hacia delante o pulsa {Up} si está disponible.",
                    "Haz clic en la flecha derecha o pulsa {Right} si está disponible.",
                    "Haz clic en la flecha izquierda o pulsa {Left} si está disponible.",
                    "Haz clic en la flecha de regreso o pulsa {Down} si está disponible. Usa X o {Back} para salir de las vistas detalladas.",
                    "En combate, haz clic en la pistola o pulsa {EquipOrUse} para equiparla o guardarla.",
                    "Apunta con el ratón. La mira roja indica un blanco. Haz clic izquierdo para disparar. Haz clic en la munición o pulsa {Reload} para recargar si tienes reserva.",
                    "Haz clic en el botiquín o pulsa {FirstAid} para curarte si tienes uno.",
                } },
            { "fr", new[]
                {
                    "Cliquez sur les boutons. Continuer ou {Continue} avance les messages. {Back} passe les scènes autorisées ou ouvre la pause. Modifiez les touches dans Options > Commandes.",
                    "Choisissez l’œil pour examiner un objet, ou pointez-le et appuyez sur {Eye}.",
                    "Choisissez la main pour interagir ou ouvrir une porte, ou pointez et appuyez sur {Hand}.",
                    "Choisissez la bouche pour parler ou goûter, ou pointez et appuyez sur {Mouth}.",
                    "Ouvrez l’inventaire par l’icône ou {Inventory}. Choisissez un objet à la souris ou aux touches directionnelles ; {Confirm} l’examine. Choisissez Inventaire ({ItemInteraction}) sur un objet puis Utiliser ou {EquipOrUse}. Carte : {Map}.",
                    "Cliquez sur la flèche avant ou appuyez sur {Up} si disponible.",
                    "Cliquez sur la flèche droite ou appuyez sur {Right} si disponible.",
                    "Cliquez sur la flèche gauche ou appuyez sur {Left} si disponible.",
                    "Cliquez sur la flèche arrière ou appuyez sur {Down} si disponible. X ou {Back} ferme les vues rapprochées.",
                    "En combat, cliquez sur le pistolet ou appuyez sur {EquipOrUse} pour le sortir ou le ranger.",
                    "Visez à la souris. Le réticule rouge indique une cible. Cliquez à gauche pour tirer. Cliquez sur les munitions ou appuyez sur {Reload} pour recharger avec des réserves.",
                    "Cliquez sur la trousse ou appuyez sur {FirstAid} pour vous soigner si vous en avez une.",
                } },
            { "it", new[]
                {
                    "Fai clic sui pulsanti. Continua o {Continue} fa avanzare i messaggi. {Back} salta le scene consentite o apre la pausa. Cambia i tasti in Opzioni > Comandi.",
                    "Scegli l’occhio per esaminare un oggetto, oppure puntalo e premi {Eye}.",
                    "Scegli la mano per interagire o aprire porte, oppure punta e premi {Hand}.",
                    "Scegli la bocca per parlare o assaggiare, oppure punta e premi {Mouth}.",
                    "Apri l’inventario con l’icona o {Inventory}. Scegli un oggetto con mouse o tasti direzionali; {Confirm} lo esamina. Scegli Inventario ({ItemInteraction}) sull’oggetto, poi Usa o {EquipOrUse}. Mappa: {Map}.",
                    "Fai clic sulla freccia avanti o premi {Up} se disponibile.",
                    "Fai clic sulla freccia destra o premi {Right} se disponibile.",
                    "Fai clic sulla freccia sinistra o premi {Left} se disponibile.",
                    "Fai clic sulla freccia indietro o premi {Down} se disponibile. X o {Back} chiude le viste ravvicinate.",
                    "In combattimento, fai clic sulla pistola o premi {EquipOrUse} per estrarla o riporla.",
                    "Mira con il mouse. Il reticolo rosso indica un bersaglio. Fai clic sinistro per sparare. Fai clic sulle munizioni o premi {Reload} per ricaricare con le riserve.",
                    "Fai clic sul kit o premi {FirstAid} per curarti se ne hai uno.",
                } },
            { "pt", new[]
                {
                    "Clica nos botões. Continuar ou {Continue} avança as mensagens. {Back} salta cenas permitidas ou abre a pausa. Muda as teclas em Opções > Controlos.",
                    "Escolhe o olho para examinar um objeto, ou aponta e prime {Eye}.",
                    "Escolhe a mão para interagir ou abrir portas, ou aponta e prime {Hand}.",
                    "Escolhe a boca para falar ou provar, ou aponta e prime {Mouth}.",
                    "Abre o inventário pelo ícone ou {Inventory}. Escolhe um objeto com rato ou teclas direcionais; {Confirm} examina-o. Escolhe Inventário ({ItemInteraction}) no objeto e depois Usar ou {EquipOrUse}. Mapa: {Map}.",
                    "Clica na seta para a frente ou prime {Up} se disponível.",
                    "Clica na seta para a direita ou prime {Right} se disponível.",
                    "Clica na seta para a esquerda ou prime {Left} se disponível.",
                    "Clica na seta para trás ou prime {Down} se disponível. X ou {Back} fecha as vistas de pormenor.",
                    "Durante o combate, clica na pistola ou prime {EquipOrUse} para a equipar ou guardar.",
                    "Aponta com o rato. A mira vermelha indica um alvo. Clica com o botão esquerdo para disparar. Clica nas munições ou prime {Reload} para recarregar com a reserva.",
                    "Clica no estojo ou prime {FirstAid} para recuperar saúde se tiveres um.",
                } },
        };

        // Ben's first monster encounter uses a separate localized reminder.
        private static readonly Dictionary<string, string> Orphan1Combat = new Dictionary<string, string>
        {
            { "en", "Click the gun button or press {EquipOrUse} to equip or holster the handgun." },
            { "de", "Klicke auf die Pistole oder drücke {EquipOrUse}, um sie zu ziehen oder wegzustecken." },
            { "es", "Haz clic en la pistola o pulsa {EquipOrUse} para equiparla o guardarla." },
            { "fr", "Cliquez sur le pistolet ou appuyez sur {EquipOrUse} pour le sortir ou le ranger." },
            { "it", "Fai clic sulla pistola o premi {EquipOrUse} per estrarla o riporla." },
            { "pt", "Clica na pistola ou prime {EquipOrUse} para a equipar ou guardar." },
        };

        // Verified against the supplied Orphan 2 English LAN (434 entries).
        // Both original tutorial rooms resolve these keys. Do not replace
        // adjacent plot dialogue, or apply the first game's key table here.
        private static readonly Dictionary<int, string> Orphan2English = new Dictionary<int, string>
        {
            { 1, "Click menu buttons with the mouse. Click Continue or press {Continue} to advance messages. Press {Back} to skip scenes when allowed. Change keys in Options > Controls." },
            { 2, "Click an object and choose the eye to examine it, or hover over it and press {Eye}." },
            { 3, "Choose the hand to interact with objects and doors, or hover over an object and press {Hand}." },
            { 4, "Click the backpack or press {Inventory} to open the inventory. To use an item on an object, choose its inventory interaction ({ItemInteraction}), select an item and click Use or press {EquipOrUse}. Click the map button or press {Map} to view the map." },
            { 5, "Click the forward arrow or press {Up} to move forward when available." },
            { 6, "In corridors, click a turn arrow to change the direction you face. You can also use {Left}, {Right} or {Down}." },
            { 7, "Directional keys prioritize turning in corridors. If a turn is unavailable, the matching movement arrow is used instead." },
            { 8, "Use the navigation arrows or direction keys to move where a path is available. Click doors to interact with them." },
            { 9, "Click the weapon button or press {EquipOrUse} to equip or holster your weapon. Aim with the mouse and left-click to attack." },
            { 10, "Aim at the flashing weak point. The targeting cursor changes when you are over a vulnerable point. For the handgun, click the ammo display or press {Reload} to reload with reserve ammunition." },
            { 11, "Click the first-aid kit button or press {FirstAid} to restore health when you have a kit." },
            { 419, "Click the pipe button or press {EquipOrUse} to equip or holster the steel pipe. Aim at the flashing weak point and left-click to swing. The pipe needs no ammunition." },
            { 420, "Click the gun button or press {EquipOrUse} to equip or holster the handgun. Aim at the flashing weak point and left-click to fire. Click the ammo display or press {Reload} to reload." },
        };

        internal static bool TryResolve(bool isSequel, string language, int index, out string text)
        {
            string id = language ?? "en";
            if (isSequel)
            {
                // Only the English sequel bank has been audited. Preserve
                // unknown language banks rather than guessing their keys.
                text = null;
                return id == "en" && Orphan2English.TryGetValue(index, out text);
            }

            if (index == 298)
                return Orphan1Combat.TryGetValue(id, out text);

            if (index >= 688 && index <= 699 && Orphan1.TryGetValue(id, out var intro))
            {
                text = intro[index - 688];
                return true;
            }

            text = null;
            return false;
        }
    }
}
