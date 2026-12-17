using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Domain.Categories;

/// <summary>
/// Recognizes well-known shops, services and bank operations in a transaction's description and title. The longest phrase found decides, so
/// <c>uber eats</c> goes before <c>uber</c>.
/// </summary>
public static class BuiltInCategoryRules
{
    /// <summary>Phrases spelled as a <see cref="SimplifiedText"/>: lower case, no accents or punctuation.</summary>
    public static readonly IReadOnlyDictionary<TransactionCategory, string[]> Phrases =
        new Dictionary<TransactionCategory, string[]>
        {
            [TransactionCategory.Groceries] =
            [
                "biedronka", "lidl", "zabka", "auchan", "carrefour", "kaufland", "dino", "netto", "aldi", "stokrotka",
                "lewiatan", "eurocash", "spolem", "polomarket", "intermarche", "delikatesy", "delikatesy centrum", "piekarnia",
                "warzywniak", "sklep spozywczy", "supermarket", "groceries", "frisco", "tesco", "makro"
            ],
            [TransactionCategory.Restaurants] =
            [
                "restauracja", "restaurant", "mcdonalds", "mcdonald s", "kfc", "burger king", "pizza hut", "pizzeria",
                "pizza", "dominos", "domino s pizza", "subway", "starbucks", "costa coffee", "kawiarnia", "cafe", "bistro",
                "kebab", "sushi", "pyszne pl", "uber eats", "glovo", "wolt", "bolt food", "lunch", "coffee", "bar mleczny"
            ],
            [TransactionCategory.Transport] =
            [
                "orlen", "shell", "circle k", "lotos", "moya", "stacja paliw", "uber", "bolt", "freenow", "free now",
                "taxi", "taksowka", "pkp", "intercity", "pkp intercity", "koleje mazowieckie", "polregio", "koleo", "mpk",
                "ztm", "jakdojade", "skycash", "mpay", "parking", "autopay autostrady", "traficar", "veturilo", "flixbus"
            ],
            [TransactionCategory.Shopping] =
            [
                "allegro", "amazon", "zalando", "rossmann", "hebe", "sephora", "douglas", "ikea", "leroy merlin",
                "castorama", "obi", "media markt", "media expert", "rtv euro agd", "x kom", "empik", "decathlon", "pepco",
                "zara", "h m", "reserved", "ccc", "temu", "aliexpress", "vinted", "olx", "tk maxx", "smyk", "shein"
            ],
            [TransactionCategory.Housing] =
            [
                "czynsz", "rent", "mortgage", "kredyt hipoteczny", "rata kredytu hipotecznego", "wspolnota mieszkaniowa",
                "spoldzielnia mieszkaniowa", "najem", "wynajem mieszkania"
            ],
            [TransactionCategory.Bills] =
            [
                "pge", "tauron", "enea", "energa", "innogy", "e on", "pgnig", "wodociagi", "mpwik", "orange", "t mobile",
                "play", "p play", "polkomtel", "plus gsm", "upc", "vectra", "inea", "netia", "prad", "internet",
                "electricity", "pgnig obrot detaliczny"
            ],
            [TransactionCategory.Subscriptions] =
            [
                "netflix", "spotify", "hbo max", "disney plus", "youtube premium", "google youtube", "apple com bill",
                "icloud", "google one", "google storage", "amazon prime", "prime video", "player pl", "tidal",
                "audible", "storytel", "legimi", "adobe", "microsoft", "openai", "chatgpt", "claude ai", "anthropic",
                "github", "dropbox", "patreon", "playstation network", "xbox"
            ],
            [TransactionCategory.Insurance] =
            [
                "pzu", "warta", "ergo hestia", "allianz", "generali", "uniqa", "compensa", "ubezpieczenie",
                "insurance", "skladka ubezpieczeniowa"
            ],
            [TransactionCategory.Health] =
            [
                "apteka", "pharmacy", "doz pl", "gemini apteka", "super pharm", "luxmed", "lux med", "medicover", "enel med",
                "znanylekarz", "dentysta", "stomatolog", "przychodnia", "szpital", "diagnostyka", "optyk", "medicine"
            ],
            [TransactionCategory.Entertainment] =
            [
                "cinema city", "multikino", "helios", "kino", "cinema", "teatr", "theatre", "muzeum", "museum", "koncert",
                "ebilet", "ticketmaster", "eventim", "steam", "steamgames", "nintendo", "multisport", "silownia", "gym"
            ],
            [TransactionCategory.Travel] =
            [
                "booking com", "booking", "airbnb", "hotel", "hostel", "ryanair", "wizz air", "wizzair", "lufthansa",
                "lot polish airlines", "polskie linie lotnicze", "easyjet", "itaka", "tui", "rainbow tours", "esky",
                "biuro podrozy"
            ],
            [TransactionCategory.Education] =
            [
                "udemy", "coursera", "duolingo", "uniwersytet", "politechnika", "szkola", "przedszkole", "czesne", "school",
                "university", "szkola jezykowa", "ksiegarnia"
            ],
            [TransactionCategory.Salary] = ["wynagrodzenie", "pensja", "wyplata wynagrodzenia", "salary", "payroll"],
            [TransactionCategory.OtherIncome] =
                ["odsetki", "interest", "premia", "bonus", "dywidenda", "dividend", "zwrot podatku", "tax refund"],
            [TransactionCategory.OwnTransfer] =
                ["przelew wlasny", "przelew wewnetrzny", "own transfer", "przelew miedzy wlasnymi rachunkami"],
            [TransactionCategory.PersonalTransfer] =
                ["przelew na telefon", "przelew na telefon blik", "blik przelew na telefon", "phone transfer"],
            [TransactionCategory.SavingsAndInvestments] =
            [
                "xtb", "degiro", "interactive brokers", "bossa", "lokata", "obligacje skarbowe",
                "fundusz inwestycyjny", "ikze", "smart saver", "savings", "oszczednosci"
            ],
            [TransactionCategory.CashWithdrawal] =
                ["bankomat", "wyplata gotowki", "wyplata z bankomatu", "euronet", "planet cash", "atm", "cash withdrawal"],
            [TransactionCategory.BankFees] =
            [
                "prowizja", "oplata za karte", "oplata za prowadzenie", "oplata za prowadzenie rachunku", "oplata bankowa",
                "bank fee", "commission"
            ]
        };

    private static readonly HashSet<TransactionCategory> IncomeOnly =
        [TransactionCategory.Salary, TransactionCategory.OtherIncome];

    private static readonly (string Phrase, TransactionCategory Category)[] LongestFirst =
    [
        .. Phrases
            .SelectMany(rule => rule.Value.Select(phrase => (Phrase: phrase, Category: rule.Key)))
            .OrderByDescending(rule => rule.Phrase.Length)
            .ThenBy(rule => rule.Phrase, StringComparer.Ordinal)
    ];

    /// <summary>The category the text points to, or <see cref="TransactionCategory.Other"/> when no rule knows it.</summary>
    public static TransactionCategory Match(TransactionDescription description, TransactionTitle? title, decimal amount)
    {
        var text = SimplifiedText.Of($"{description.Value} {title?.Value}");
        foreach (var (phrase, category) in LongestFirst)
        {
            if ((amount > 0 || !IncomeOnly.Contains(category)) && text.Mentions(phrase))
            {
                return category;
            }
        }

        return TransactionCategory.Other;
    }
}
