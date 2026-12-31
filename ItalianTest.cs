using System;
using System.IO;
class ItalianTest {
    static void Check(bool yes){if(!yes)throw new Exception("Italian test failed");}
    static void Main(){
        var o=new Options();Check(o.DictationCode=="en");
        o.ReadValue("DictationCode","IT");o.Normalize();Check(o.Copy().DictationCode=="it"&&o.Spoken=="auto");
        o.ReadValue("DictationCode","zz");o.Normalize();Check(o.DictationCode=="en");
        Check(LanguageSupport.Command("a capo","it")==LanguageSupport.Edit.Line);
        Check(LanguageSupport.Command("a capo","en")==LanguageSupport.Edit.None);
        Check(LanguageSupport.Command("cancella l’ultima frase","it")==LanguageSupport.Edit.Undo);
        Check(Term.Reserved("nuovo paragrafo"));
        Check(LanguageSupport.Live("it").Legacy=="model-it");
        string warning;
        using(var pass=new Dictation(false,true,120,0,"it")){
            pass.Commit("buongiorno");pass.Commit("a capo");pass.Commit("elimina");pass.Commit("cancella ultima frase");pass.Commit("perché");pass.Commit("nuovo paragrafo");pass.Commit("grazie");
            string result=pass.Render(new Vocabulary(""),"",()=>false,(x,y)=>{},out warning);
            Check(result=="buongiorno\r\nperché\r\n\r\ngrazie");
        }
        using(var pass=new Dictation(false,true)){
            pass.Commit("hello");pass.Commit("new line");pass.Commit("world");
            Check(pass.Render(new Vocabulary(""),"",()=>false,(x,y)=>{},out warning)=="hello\r\nworld");
        }
        Console.WriteLine("Italian and English command isolation, Unicode, buffered undo and line breaks, model presence, language preference normalization and migration passed.");
    }
}
