using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Makes sense of a sentence that Ears.cs has written down: is it a question, a greeting, or does somebody ask whether you are a mimic?
// The rules for all languages are tried on every sentence, because the language of a short sentence is often guessed wrong.
public static class Words
{
    public enum Kind { Nothing, Other, Question, YesNo, Greeting, Accuse }

    // Small letters without accents and signs. Letters of other scripts stay.
    public static string Plain(string s)
    {
        var b = new StringBuilder(" ");
        foreach (char c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (c < 0x370 && CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue; // only accents of Latin letters: in other scripts they matter
            char x = c == 'ł' ? 'l' : c == 'ı' ? 'i' : c == 'ß' ? 's' : c;
            if (char.IsLetterOrDigit(x) || CharUnicodeInfo.GetUnicodeCategory(x) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark) b.Append(x); else if (b[b.Length - 1] != ' ') b.Append(' ');
        }
        return b.ToString().TrimEnd().Normalize(NormalizationForm.FormC) + " ";
    }

    static Regex Any(string words) => new Regex(" (" + string.Join("|", words.Split(',').Select(w => Regex.Escape(Plain(w).Trim()).Replace("\\*", "[^ ]*"))) + ") ");
    static Regex Part(string words) => new Regex(string.Join("|", words.Split(',').Select(w => Regex.Escape(Plain(w).Trim()))));

    // the thing itself, and how a machine that never heard the word writes it down
    static readonly Regex mimic = Part("mimic,mimmick,mimec,memic,mymic,mimik,un mime,a mime,mimick,mimique,mimmic,mimeck,мимик,мімік,ミミック,미믹,模仿者,拟态,擬態,拟态怪,مقلد,ميميك");
    static readonly Regex fake = Any("fake,a fake,not real,arent real,aren t real,isn t real,isnt real,imposter,impostor,imposters,faux,fausse,imposteur,pas reel,pas reelle,falso,falsa,finto,finta,impostora,impostore,farsante,unecht,nicht echt,hochstapler,nep,niet echt,bedrieger,falsk,fejk,falszywy,falszywa,oszustem,oszust,nieprawdziwy,фальшивый,фальшивая,фейк,фейковый,ненастоящий,ненастоящая,самозванец,підробка,несправжній,sahte,sahtekar,مزيف,مزيفة,नकली");
    static readonly Regex real = Any("real,a real person,human,a human,a bot,a robot,vrai,vraie,reel,reelle,humain,humaine,un robot,un bot,de verdad,humano,humana,verdadeiro,verdadeira,de verdade,vero,vera,reale,umano,umana,echt,ein mensch,ein bot,een mens,akta,manniska,prawdziwy,prawdziwa,czlowiekiem,настоящий,настоящая,человек,бот,справжній,справжня,gercek,insan,حقيقي,حقيقية,असली");
    static readonly Regex you = Any("et tu,are you,you aren t,you arent,you are,you re,youre,your a,your the,ur a,ya a,you the,r u,you a,you fake,es tu,tu es,t es,vous etes,etes vous,toi t es,eres,sos,es usted,usted es,tu eres,voce e,voce,tu e,sei,siete,tu sei,bist du,du bist,bist,sind sie,ben je,ben jij,je bent,jij bent,ar du,du ar,er du,du er,jestes,ty jestes,czy ty,ты,вы,ти,ви,misin,sen,أنت,انت,هل أنت,तुम,आप,तू");
    // here nobody says "you", or nothing stands between the words
    static readonly Regex him = Any("he s a,he is a,she s a,she is a,is he,is she,that s a,that s the,he s the,she s the,hes a,thats a,this is a,c est un,c est le"); // pointing at it while it stands there
    static readonly Regex tu = Any("tu"); // enough next to the plain words, however the rest was understood
    static readonly Regex sameWord = Part("偽物,にせもの,ニセモノ,本物,가짜,진짜야,진짜니,진짜 사람,假的,冒牌,是真人,真的人");
    // they talk about it, they do not ask you
    static readonly Regex about = Any("did you see,see,seen,saw,where,find,found,hear,heard,know,scared,think,kill,ou,vois,vu,vois tu,sais,donde,visto,ves,sabes,onde,viu,dove,wo,gesehen,siehst,weist,weisst,где,видел,видишь,gdzie,widzisz,nerede");

    static readonly Regex greeting = Any("hi,hey,hello,yo,sup,hiya,good morning,good evening,salut,bonjour,bonsoir,coucou,allo,hola,buenas,buenos dias,oi,ola,bom dia,ciao,buongiorno,hallo,moin,servus,guten tag,hoi,hej,hejsan,czesc,siema,привет,здравствуйте,здарова,привіт,merhaba,selam,مرحبا,السلام عليكم,नमस्ते");
    static readonly Regex wh = Any("who,what,whats,when,where,why,how,which,whose,qui,quoi,que,quel,quelle,quand,ou,pourquoi,comment,combien,quien,quienes,cual,cuando,donde,por que,porque,como,cuanto,quem,qual,quando,onde,quanto,chi,cosa,che,dove,perche,wer,was,wann,wo,warum,wie,welche,welcher,wieso,wie viel,wat,wanneer,waar,waarom,hoe,welke,vem,vad,nar,var,varfor,hur,kto,co,kiedy,gdzie,dlaczego,jak,кто,что,когда,где,почему,как,зачем,сколько,хто,що,коли,де,чому,як,kim,ne,ne zaman,nerede,neden,nasil,من,ماذا,متى,أين,لماذا,كيف,कौन,क्या,कब,कहाँ,क्यों,कैसे");
    static readonly Regex polite = new Regex("^ (est ce que|est ce qu) "); // "que" asks nothing here
    static readonly Regex asks = new Regex("^ (who|what|whats|when|where|why|how|which|are you|is it|is he|is she|is that|is there|do you|does|did you|can you|can i|can we|could you|will you|would you|should we|have you|was it|est ce|qu est ce|pourquoi|comment|combien|es tu|as tu|tu veux|veux tu|quien|donde|por que|cuando|quem|onde|dove|perche|wer|warum|wieso|bist du|hast du|kannst du|willst du|waarom|kto|gdzie|dlaczego|czy|кто|где|почему|зачем|когда) ");
    static readonly Regex agree = Any("yes,yeah,yep,yup,sure,of course,no,nah,nope,never,maybe,i dont know,i don t know,dunno,idk,oui,ouais,non,peut etre,je sais pas,je ne sais pas,bien sur,si,claro,no se,quizas,sim,nao,talvez,nao sei,certo,forse,non lo so,ja,jo,nein,nee,vielleicht,weiss nicht,weis nicht,misschien,nej,kanske,tak,nie,moze,nie wiem,да,нет,не знаю,может,так,ні,evet,hayir,belki,نعم,لا,हाँ,नहीं");
    static readonly Regex agreeEast = new Regex("^ ?(はい|うん|いいえ|ううん|いや|네|응|아니|是|对|不|没有|好)");
    static readonly HashSet<string> small = new HashSet<string>("this that with have what your youre just like they them from there here were will would could about dont does very then than when where avec pour dans mais vous nous elle cette c'est est pas une para pero como esta este porque nicht dass eine einen aber auch wenn".Split(' '));

    public static bool Asks(string text) => text.IndexOfAny(new[] { '?', '？', '؟' }) >= 0 || asks.IsMatch(Plain(text));
    public static bool Agrees(string text) { var p = Plain(text); return agreeEast.IsMatch(p) && p.Length < 14 || agree.IsMatch(p) && p.Split(' ').Length < 9 && agree.Match(p).Index < 8; }
    public static bool Greets(string text) { var p = Plain(text); return greeting.IsMatch(p) && greeting.Match(p).Index < 4 && p.Split(' ').Length < 9 || Regex.IsMatch(p, "^ ?(こんにちは|おはよう|やあ|안녕|你好|嗨)"); }

    // "Did you see the mimic?": they talk about it and do not mean you. "I think you are a mimic" is something else.
    static bool Tells(string p) => about.IsMatch(p) && !Regex.IsMatch(p, " (think|know|knew) (that )?(you|he|she|ur|your) ");
    public static bool About(string text) => text != null && Tells(Plain(text));

    // whole: false when it is only the beginning of a sentence. "Are you real" can still become "are you really coming".
    public static Kind Of(string text, bool whole = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return Kind.Nothing;
        text = Regex.Replace(text, @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*|♪", " "); // [music], (laughs): not said by anybody
        string p = Plain(text); if (p.Trim().Length == 0) return Kind.Nothing;
        bool question = Asks(text), toYou = you.IsMatch(p);
        if (!Tells(p))
        {
            if (Regex.IsMatch(p, "^ ((a|an|un) )?(mimics? ?)+$")) return Kind.Accuse; // just the word, pointing at somebody
            if (mimic.IsMatch(p) && him.IsMatch(p)) return Kind.Accuse;
            if ((mimic.IsMatch(p) || fake.IsMatch(p)) && (toYou || question && tu.IsMatch(p) || question && p.Split(' ').Length < 6)) return Kind.Accuse;
            if (whole && real.IsMatch(p) && toYou && question && p.Split(' ').Length < 10) return Kind.Accuse;
            if (sameWord.IsMatch(p) && (question || p.Contains("你") || p.Contains("か"))) return Kind.Accuse;
        }
        if (Greets(text) && !(question && p.Split(' ').Length > 6)) return Kind.Greeting;
        if (!question) return Kind.Other;
        return !polite.IsMatch(p) && wh.IsMatch(p) ? Kind.Question : Kind.YesNo;
    }

    // How well something you said before answers this. Higher is better.
    public static float Fits(string answer, Kind kind, string question)
    {
        if (answer == null) return 0;
        var is_ = Of(answer); if (is_ == Kind.Nothing) return -4;
        float fit = 0.3f; bool asked = kind is Kind.Question or Kind.YesNo;
        if (asked && is_ is Kind.Question or Kind.YesNo) fit -= 2;
        if (is_ == Kind.Accuse) fit -= 3;
        if (kind == Kind.YesNo && Agrees(answer)) fit += 3; else if (kind == Kind.Question && Agrees(answer)) fit += 0.4f;
        if (kind == Kind.Greeting && is_ == Kind.Greeting) fit += 3; else if (is_ == Kind.Greeting) fit -= 1;
        // it goes on about the same thing
        var mine = new HashSet<string>(Plain(answer).Split(' ').Where(w => w.Length > 3 && !small.Contains(w)));
        fit += 1.3f * Math.Min(2, Plain(question ?? "").Split(' ').Distinct().Count(mine.Contains));
        return fit;
    }
}
