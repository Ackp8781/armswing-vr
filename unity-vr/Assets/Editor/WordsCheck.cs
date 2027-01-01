using System.Linq;
using UnityEngine;

// Sentences in many languages, as text: what the mimic makes of them.
public static class WordsCheck
{
    public static void Run()
    {
        var all = new (string kind, string text)[]
        {
            ("Accuse", "Are you a mimic?|are you fake|You're a mimic!|Your a mimic|your a mimic bro|He's a mimic!|That's a mimic!|Mimic!|Mimic, mimic!|I think you're a mimic.|I know you're the mimic!|You are not real, are you?|Are you real?|bro are you an impostor?|Es-tu un mimic ?|T'es faux ?|Tu es un imposteur !|Est-ce que tu es réel ?|¿Eres un mímico?|¿Eres falso?|Eres un impostor|Você é falso?|Você é um mimic?|Sei un mimic?|Sei falso?|Bist du ein Mimic?|Bist du echt?|Du bist fake!|Ben je nep?|Ben je een mimic?|Jesteś prawdziwy?|Jesteś mimikiem?|Ты мимик?|Ты настоящий?|Ти справжній?|Är du falsk?|Sen sahte misin?|هل أنت حقيقي؟|क्या तुम नकली हो?|偽物なの？|ミミックなの？|너 가짜야?|你是假的吗？"),
            ("Question", "Where are you going?|What's your name?|Où vas-tu ?|Pourquoi tu cours ?|¿Dónde estás?|Onde você está?|Dove vai?|Was machst du?|Waar ben je?|Gdzie jesteś?|Что ты делаешь?|Де ти?"),
            ("YesNo", "Do you want to play?|Did you see the mimic over there?|Is it cold?|Est-ce que tu veux jouer ?|Tu as vu mon ami ?|Tu as vu un mimic ?|¿Quieres jugar?|Quer brincar?|Vuoi giocare?|Willst du spielen?|Wil je spelen?|Chcesz grać?|Хочешь играть?|遊びたい？|놀고 싶어?"),
            ("Greeting", "Hey, hello!|Hi|Salut, ça va ?|Hola|Oi!|Ciao|Hallo|Cześć|Привет|こんにちは|안녕|你好"),
            ("Other", "This place is really creepy.|There is a mimic behind the slide.|I saw a mimic.|I think it is cold.|I know where you are hiding.|I saw your mimic friend over there.|That's a fake tree.|Il fait noir ici.|J'ai vu un mimic là-bas.|C'est un faux arbre.|Hay un mímico.|Das ist echt gruselig.|Тут темно."),
            ("Nothing", "|...|[Music]|(musique)|♪"),
        };
        int wrong = 0, n = 0;
        foreach (var (kind, list) in all) foreach (var text in list.Split('|')) { n++; var got = Words.Of(text).ToString(); if (got != kind) { wrong++; Debug.Log($"[check] WRONG \"{text}\": {got}, should be {kind}"); } }
        foreach (var (say, kind) in new[] { ("Yes!", true), ("Non, pas du tout", true), ("I don't know", true), ("Nein", true), ("Да", true), ("I am over here at the slide", false) }) { n++; if (Words.Agrees(say) != kind) { wrong++; Debug.Log($"[check] WRONG {say}: an answer {!kind}"); } }
        Debug.Log($"[check] words: {n - wrong} of {n} right");
    }
}
