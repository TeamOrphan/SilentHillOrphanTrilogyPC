using System.Collections.Generic;
namespace SilentHillPort.Core {
 public static class PCInterfaceLocalization {
 static readonly Dictionary<string,string[]> Texts=new Dictionary<string,string[]> {
  {"Interaction interface",new[]{"Interaktionsmenü","Menú de interacción","Menu d’interaction","Menu interazioni","Menu de interação"}},
  {"Original",new[]{"Original","Original","Original","Originale","Original"}},
  {"Orphan 3 (sepia)",new[]{"Orphan 3 (Sepia)","Orphan 3 (sepia)","Orphan 3 (sépia)","Orphan 3 (seppia)","Orphan 3 (sépia)"}},
  {"Requires Orphan 3 graphics",new[]{"Benötigt Orphan 3-Grafiken","Requiere gráficos de Orphan 3","Nécessite les graphismes d’Orphan 3","Richiede la grafica di Orphan 3","Requer gráficos de Orphan 3"}},
  {"Enhanced combat",new string[]{"Erweiterter Kampf","Combate mejorado","Combat amélioré","Combattimento avanzato","Combate melhorado"}},
  {"Controls",new string[]{"Steuerung","Controles","Commandes","Comandi","Controlos"}},
  {"Action",new string[]{"Aktion","Acción","Action","Azione","Ação"}},
  {"Primary",new string[]{"Primär","Principal","Principale","Primario","Principal"}},
  {"Alternate",new string[]{"Alternativ","Alternativa","Secondaire","Alternativo","Alternativa"}},
  {"Reset bindings",new string[]{"Tasten zurücksetzen","Restablecer teclas","Réinitialiser touches","Ripristina tasti","Repor teclas"}},
  {"Press a new key. Escape cancels. Delete clears an alternate.",new string[]{"Neue Taste drücken. Esc bricht ab. Entf löscht eine Alternativtaste.","Pulsa una tecla. Esc cancela. Supr borra la alternativa.","Appuyez sur une touche. Échap annule. Suppr efface la seconde touche.","Premi un tasto. Esc annulla. Canc rimuove il tasto alternativo.","Prime uma tecla. Esc cancela. Delete limpa a alternativa."}},
  {"Press a key for Back. Cancel closes capture. Delete clears an alternate.",new string[]{"Taste für Zurück drücken. Abbrechen schließt. Entf löscht Alternativtaste.","Pulsa una tecla para Atrás. Cancelar cierra. Supr borra alternativa.","Choisissez la touche Retour. Annuler ferme. Suppr efface la seconde touche.","Premi un tasto per Indietro. Annulla chiude. Canc rimuove il tasto alternativo.","Prime uma tecla para Voltar. Cancelar fecha. Delete limpa a alternativa."}},
  {"That key is reserved or unavailable.",new string[]{"Diese Taste ist reserviert oder nicht verfügbar.","Tecla reservada o no disponible.","Touche réservée ou indisponible.","Tasto riservato o non disponibile.","Tecla reservada ou indisponível."}},
  {"Key already assigned.",new string[]{"Taste bereits belegt.","Tecla ya asignada.","Touche déjà attribuée.","Tasto già assegnato.","Tecla já atribuída."}},
  {"Equip / use item",new string[]{"Waffe / Gegenstand","Equipar / usar","Équiper / utiliser","Equipaggia / usa","Equipar / usar"}},
  {"Up / forward",new string[]{"Hoch / vorwärts","Arriba / avanzar","Haut / avancer","Su / avanti","Cima / avançar"}},
  {"Right / turn right",new string[]{"Rechts / drehen","Derecha / girar","Droite / tourner","Destra / gira","Direita / virar"}},
  {"Down / back",new string[]{"Runter / zurück","Abajo / atrás","Bas / arrière","Giù / indietro","Baixo / trás"}},
  {"Left / turn left",new string[]{"Links / drehen","Izquierda / girar","Gauche / tourner","Sinistra / gira","Esquerda / virar"}},
  {"Confirm / examine",new string[]{"Bestätigen / ansehen","Confirmar / examinar","Confirmer / examiner","Conferma / esamina","Confirmar / examinar"}},
  {"Back / skip / pause",new string[]{"Zurück / überspringen","Atrás / saltar / pausa","Retour / passer / pause","Indietro / salta / pausa","Voltar / saltar / pausa"}},
  {"Eye",new string[]{"Auge","Ojo","Œil","Occhio","Olho"}},
  {"Hand",new string[]{"Hand","Mano","Main","Mano","Mão"}},
  {"Mouth (Orphan 1)",new string[]{"Mund (Orphan 1)","Boca (Orphan 1)","Bouche (Orphan 1)","Bocca (Orphan 1)","Boca (Orphan 1)"}},
  {"Item interaction",new string[]{"Gegenstand benutzen","Usar objeto","Utiliser un objet","Usa oggetto","Usar objeto"}},
  {"Previous page",new string[]{"Vorige Seite","Página anterior","Page précédente","Pagina precedente","Página anterior"}},
  {"Next page",new string[]{"Nächste Seite","Página siguiente","Page suivante","Pagina successiva","Página seguinte"}},
  {"Beginning",new string[]{"Anfang","Inicio","Début","Inizio","Início"}},
  {"End",new string[]{"Ende","Fin","Fin","Fine","Fim"}},
  {"Fullscreen",new string[]{"Vollbild","Pantalla completa","Plein écran","Schermo intero","Ecrã inteiro"}},
  {"Holster",new string[]{"Wegstecken","Guardar","Ranger","Riponi","Guardar"}},
  {"Equip gun",new string[]{"Pistole ziehen","Equipar pistola","Sortir le pistolet","Estrai pistola","Equipar pistola"}},
  {"Equip steel pipe",new string[]{"Rohr ausrüsten","Equipar tubo","Sortir le tuyau","Estrai tubo","Equipar tubo"}},
  {"Audio",new[]{"Audio","Audio","Audio","Audio","Áudio"}},
  {"Music",new[]{"Musik","Música","Musique","Musica","Música"}},
  {"Ambience",new[]{"Umgebung","Ambiente","Ambiance","Ambiente","Ambiente"}},
  {"Voice",new[]{"Stimme","Voz","Voix","Voce","Voz"}},
  {"Voice playback",new[]{"Sprachausgabe","Voces","Voix activées","Voci","Reprodução de voz"}},
  {"Effects",new[]{"Effekte","Efectos","Effets","Effetti","Efeitos"}},
  {"Replacement audio",new[]{"Ersatzaudio","Audio alternativo","Audio alternatif","Audio alternativo","Áudio alternativo"}},
  {"Replacement graphics",new[]{"Ersatzgrafik","Gráficos alternativos","Graphismes alternatifs","Grafica alternativa","Gráficos alternativos"}},
  {"Restart",new[]{"Neustart","Reiniciar","Redémarrer","Riavvio","Reiniciar"}},
  {"On",new[]{"An","Sí","Oui","Sì","Sim"}},
  {"Off",new[]{"Aus","No","Non","No","Não"}},
  {"Continue checkpoint?",new string[]{"Spielstand fortsetzen?","¿Continuar punto de control?","Reprendre la sauvegarde ?","Continuare dal salvataggio?","Continuar o ponto de controlo?"}},
  {"Character: ",new string[]{"Figur: ","Personaje: ","Personnage : ","Personaggio: ","Personagem: "}},
  {"Area: ",new string[]{"Bereich: ","Zona: ","Zone : ","Area: ","Área: "}},
  {"Unknown",new string[]{"Unbekannt","Desconocido","Inconnu","Sconosciuto","Desconhecido"}},
  {"Continue",new string[]{"Weiter","Continuar","Continuer","Continua","Continuar"}},
  {"New Game",new string[]{"Neues Spiel","Nueva partida","Nouvelle partie","Nuova partita","Novo jogo"}},
  {"Menu",new string[]{"Menü","Menú","Menu","Menu","Menu"}},
  {"Options",new string[]{"Optionen","Opciones","Options","Opzioni","Opções"}},
  {"Quit",new string[]{"Beenden","Salir","Quitter","Esci","Sair"}},
  {"Back",new string[]{"Zurück","Atrás","Retour","Indietro","Voltar"}},
  {"Exit",new string[]{"Verlassen","Salir","Quitter","Esci","Sair"}},
  {"Volume: ",new string[]{"Lautstärke: ","Volumen: ","Volume : ","Volume: ","Volume: "}},
  {"Display: Fullscreen",new string[]{"Anzeige: Vollbild","Pantalla completa","Plein écran","Schermo intero","Ecrã inteiro"}},
  {"Display: Windowed",new string[]{"Anzeige: Fenster","Modo ventana","Mode fenêtré","Modalità finestra","Modo janela"}},
  {"Language: ",new string[]{"Sprache: ","Idioma: ","Langue : ","Lingua: ","Idioma: "}},
  {"Reset settings",new string[]{"Einstellungen zurücksetzen","Restablecer ajustes","Réinitialiser les réglages","Ripristina impostazioni","Repor definições"}},
  {"Return to title?",new string[]{"Zum Hauptmenü?","¿Volver al menú principal?","Retour au menu principal ?","Tornare al menu principale?","Voltar ao menu principal?"}},
  {"Return to title",new string[]{"Zum Hauptmenü","Volver al menú principal","Retour au menu principal","Torna al menu principale","Voltar ao menu principal"}},
  {"Paused",new string[]{"Pause","En pausa","Pause","Pausa","Pausa"}},
  {"Cancel",new string[]{"Abbrechen","Cancelar","Annuler","Annulla","Cancelar"}},
  {"Resume",new string[]{"Fortsetzen","Reanudar","Reprendre","Riprendi","Retomar"}},
  {"Skip Cutscene",new string[]{"Szene überspringen","Saltar escena","Passer la scène","Salta scena","Saltar cena"}},
  {"Skip Tutorial",new string[]{"Tutorial überspringen","Saltar tutorial","Passer le tutoriel","Salta tutorial","Saltar tutorial"}},
  {"Choose",new string[]{"Auswählen","Elegir","Choisir","Scegli","Escolher"}},
  {"Game Over",new string[]{"Spiel vorbei","Fin de partida","Partie terminée","Partita finita","Fim de jogo"}},
  {"Inventory",new string[]{"Inventar","Inventario","Inventaire","Inventario","Inventário"}},
  {"Map",new string[]{"Karte","Mapa","Carte","Mappa","Mapa"}},
  {"First aid kit",new string[]{"Erste-Hilfe-Set","Botiquín","Trousse de secours","Kit di pronto soccorso","Kit de primeiros socorros"}},
  {"Reload handgun",new string[]{"Pistole nachladen","Recargar pistola","Recharger le pistolet","Ricarica pistola","Recarregar pistola"}},
  {"Reloading...",new string[]{"Nachladen...","Recargando...","Rechargement...","Ricarica...","A recarregar..."}},
  {"Reserve: ",new string[]{"Reserve: ","Reserva: ","Réserve : ","Riserva: ","Reserva: "}},
  {"Holster (E)",new string[]{"Wegstecken (E)","Guardar (E)","Ranger (E)","Riponi (E)","Guardar (E)"}},
  {"Equip gun (E)",new string[]{"Pistole ziehen (E)","Equipar pistola (E)","Sortir le pistolet (E)","Estrai pistola (E)","Equipar pistola (E)"}},
  {"Equipped",new string[]{"Gezogen","Equipada","Équipé","Equipaggiata","Equipada"}},
  {"Basement",new string[]{"Keller","Sótano","Sous-sol","Seminterrato","Cave"}},
  {"Floor 1",new string[]{"Etage 1","Planta 1","Étage 1","Piano 1","Piso 1"}},
  {"Floor 2",new string[]{"Etage 2","Planta 2","Étage 2","Piano 2","Piso 2"}},
  {"Examine",new string[]{"Untersuchen","Examinar","Examiner","Esamina","Examinar"}},
  {"Use",new string[]{"Benutzen","Usar","Utiliser","Usa","Usar"}},
  {"No items",new string[]{"Keine Gegenstände","Sin objetos","Aucun objet","Nessun oggetto","Sem objetos"}},
  {"Room: ",new string[]{"Raum: ","Sala: ","Pièce : ","Stanza: ","Sala: "}},
  {"Cancel / F8",new string[]{"Abbrechen / F8","Cancelar / F8","Annuler / F8","Annulla / F8","Cancelar / F8"}},
  {"Debug scenario jump (resets run)",new string[]{"Debug: Szenariowechsel (Neustart)","Depuración: cambiar escenario (reinicio)","Débogage : changer de scénario (réinitialisation)","Debug: cambia scenario (riavvio)","Depuração: mudar cenário (reinício)"}},
  {"Fresh scenario; prior equipment recovered from backpack.",new string[]{"Neues Szenario; bisherige Ausrüstung aus dem Rucksack.","Nuevo escenario; equipo anterior recuperado de la mochila.","Nouveau scénario ; équipement précédent récupéré dans le sac.","Nuovo scenario; equipaggiamento precedente recuperato dallo zaino.","Novo cenário; equipamento anterior recuperado da mochila."}},
  {"Progress since the last checkpoint will be lost.",new string[]{"Fortschritt seit dem letzten Speicherpunkt geht verloren.","Se perderá el progreso desde el último punto de control.","La progression depuis le dernier point de sauvegarde sera perdue.","I progressi dall’ultimo checkpoint andranno persi.","O progresso desde o último ponto de controlo será perdido."}},
  {"New Game replaces the checkpoint only when a new checkpoint is reached.",new string[]{"Ein neues Spiel ersetzt den Speicherstand erst am nächsten Speicherpunkt.","Una nueva partida sustituye el guardado al llegar a otro punto de control.","Une nouvelle partie remplace la sauvegarde au prochain point de sauvegarde.","Una nuova partita sostituisce il salvataggio al prossimo checkpoint.","Um novo jogo substitui a gravação ao chegar a outro ponto de controlo."}},
  {"No valid checkpoint available.",new string[]{"Kein gültiger Speicherstand vorhanden.","No hay un punto de control válido.","Aucune sauvegarde valide.","Nessun salvataggio valido.","Sem ponto de controlo válido."}},
  {"Unable to load checkpoint. New Game is available.",new string[]{"Speicherstand konnte nicht geladen werden. Ein neues Spiel ist möglich.","No se pudo cargar el guardado. Puedes iniciar una nueva partida.","Impossible de charger la sauvegarde. Une nouvelle partie est possible.","Impossibile caricare il salvataggio. Puoi iniziare una nuova partita.","Não foi possível carregar a gravação. Podes iniciar um novo jogo."}},
  {"Checkpoint could not be saved.",new string[]{"Speichern fehlgeschlagen.","No se pudo guardar la partida.","Impossible de sauvegarder.","Impossibile salvare la partita.","Não foi possível guardar o jogo."}},
  {"{0} received.",new string[]{"Erhalten: {0}.","Objeto recibido: {0}.","Objet reçu : {0}.","Oggetto ricevuto: {0}.","Objeto recebido: {0}."}},
  {"{0} rounds",new string[]{"{0} Patronen","{0} balas","{0} balles","{0} proiettili","{0} balas"}},
  {"Language",new string[]{"Sprache","Idioma","Langue","Lingua","Idioma"}},
 };
 public static string Resolve(string language, string key)
 {
  if (key == null) return null;
  int i = System.Array.IndexOf(new[] { "de", "es", "fr", "it", "pt" }, language);
  if (i >= 0 && Texts.TryGetValue(key, out var values)) return values[i];
  switch (key)
  {
   case "Interaction interface": return "Interaction Interface";
   case "Enhanced combat": return "Enhanced Combat";
   case "Reset settings": return "Reset Settings";
   case "Reset bindings": return "Reset Bindings";
   case "Replacement graphics": return "Replacement Graphics";
   case "Replacement audio": return "Replacement Audio";
   case "Voice playback": return "Voice Playback";
   case "Volume: ": return "Master Volume";
   case "Music": return "Music Volume";
   case "Effects": return "Sound Effects";
   case "Ambience": return "Ambience Volume";
   case "Voice": return "Voice Volume";
   case "Return to title": return "Return to Title";
   case "Return to title?": return "Return to Title?";
   case "Orphan 3 (sepia)": return "Orphan 3 (Sepia)";
   case "Requires Orphan 3 graphics": return "Requires Orphan 3 Graphics";
   default: return key;
  }
 }
 }
}
