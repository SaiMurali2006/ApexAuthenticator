namespace ApexAuth.Core.Security;

internal static class CommonPasswords
{
    // The heads of public breach lists, plus words people reach for when naming this app.
    public static readonly string[] Words = """
        password passwort passw0rd passwd pass welcome willkommen admin administrator root login user guest test
        default secret geheim master access letmein changeme trustno1 iloveyou ichliebedich loveyou love lovely
        qwerty qwertz azerty asdf zxcvbn abc123 abcd1234 a1b2c3 a1b2c3d4 a1b2c3d4e5 q1w2e3 q1w2e3r4 q1w2e3r4t5 1q2w3e
        1q2w3e4r 1q2w3e4r5t 1qaz2wsx zaq12wsx qazwsx abc hello hallo hola bonjour whatever nothing please thanks
        monkey dragon tiger lion bear wolf eagle panther falcon mustang horse butterfly dolphin turtle chicken
        puppy kitten doggy buddy lucky bailey charlie maggie max bella rocky ginger pepper cookie banana cheese
        chocolate schokolade orange apple cherry coffee pizza sugar honey sunshine sonne summer sommer winter spring autumn
        monday friday sunday january october november december flower blume rainbow diamond silver golden purple black
        blue green yellow angel engel heaven princess prinzessin prince queen king knight ninja samurai pirate
        wizard magic merlin gandalf hunter ranger soldier killer shadow ghost phantom phoenix hacker matrix
        computer internet google facebook samsung microsoft windows android iphone laptop server network
        starwars pokemon pikachu naruto minecraft fortnite superman batman spiderman ironman superstar rockstar
        football fussball baseball basketball soccer hockey tennis golf arsenal chelsea liverpool barcelona juventus
        bayern rapid austria vienna wien london berlin america ferrari porsche mercedes yamaha harley corvette
        michael michelle jessica jennifer daniel thomas andrew joshua matthew anthony robert william george jordan
        ashley amanda nicole hannah sophie anna maria laura julia lukas david alexander christian andreas stefan
        family familie mother father mama papa baby schatz schatzi friend freunde forever freedom freiheit money
        business office company school schule student teacher music guitar party player gamer
        vault authenticator apexauth security safe code token account backup
        """.Split((char[])[' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
}
