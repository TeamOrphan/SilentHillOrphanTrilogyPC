using System.Linq;

namespace SilentHillPort.Orphan3
{
    // Temporary PC compatibility feedback for the two confirmed opening recipes.
    // Original localization files remain untouched; native alternate lookup is
    // still under investigation. Do not use bag ownership to hide arbitrary props.
    internal static class Orphan3RecipeFeedback
    {
        internal static bool NeedsIceConsumption(int rule, int trigger, int target, int item,
            Orphan3GameState state, int[][] effects)
        {
            return rule == 7 && trigger == 6 && target == 37 && item == 105 &&
                state.EventActive && state.Event == 10 && state.Scenario == 1 && state.World == 1 &&
                !state.IceUsed && state.HasItem(105) &&
                effects.Any(e => e[0] == 7 && e[1] == 106) &&
                !effects.Any(e => e[0] == 8 && e[1] == 105);
        }

        internal static string ChainRemoved(string language)
        {
            switch (language)
            {
                case "de": return "Die Kette wurde bereits entfernt.";
                case "fr": return "La chaîne a déjà été retirée.";
                case "es": return "Ya he quitado la cadena.";
                case "it": return "La catena è già stata rimossa.";
                case "pt": return "A corrente já foi retirada.";
                default: return "The chain has already been removed.";
            }
        }

        internal static string PaperRemoved(string language)
        {
            switch (language)
            {
                case "de": return "Das Papierfragment wurde bereits genommen.";
                case "fr": return "Le morceau de papier a déjà été pris.";
                case "es": return "Ya he recogido el fragmento de papel.";
                case "it": return "Ho già preso il frammento di carta.";
                case "pt": return "Já peguei o fragmento de papel.";
                default: return "I've already taken the paper fragment.";
            }
        }

        internal static string PanCooled(string language)
        {
            switch (language)
            {
                case "de": return "Die Pfanne ist abgekühlt. Ich habe den Schlüssel bereits genommen.";
                case "fr": return "La poêle a refroidi. J'ai déjà pris la clé.";
                case "es": return "La sartén se ha enfriado. Ya he cogido la llave.";
                case "it": return "La padella si è raffreddata. Ho già preso la chiave.";
                case "pt": return "A frigideira arrefeceu. Já peguei a chave.";
                default: return "The pan has cooled down. I've already taken the key.";
            }
        }
    }
}
