using System;
using System.IO;
using UnityEngine;

namespace VampireHunter.Crypt
{
    public sealed partial class CryptChapter
    {
        string protectedSavePath;
        public bool SaveRecoveryRequired => protectedSavePath == SavePath;
        public bool SaveWriteFailed { get; private set; }
        public string SaveNotice { get; private set; }
        public string RecoveryArchive { get; private set; }

        static bool IsStorageError(Exception error) => error is IOException || error is UnauthorizedAccessException
            || error is ArgumentException || error is NotSupportedException || error is System.Security.SecurityException;

        static bool ValidProgress(CryptProgress value)
        {
            if(value==null || value.schemaVersion<1 || value.schemaVersion>3 || value.committedC<0 || value.committedC>100
                || value.pendingC<0 || value.pendingC>100 || value.committedC+value.pendingC>100
                || value.potions<0 || value.bp<0 || value.savedHP>100)return false;
            if(value.phase!="Explore" && value.phase!="Combat" && value.phase!="Cleared")return false;
            if(value.cleared!=(value.phase=="Cleared") || value.cleared && !value.infected)return false;
            // Schema one predates the echo gate; completed/combat saves migrate that gate below.
            bool echo=value.echoAttuned || value.schemaVersion==1 && (value.cleared || value.InCombat);
            if((value.InCombat || value.cleared) && (!value.infected || !echo))return false;
            if(!value.InCombat && value.pendingC!=0)return false;
            if((value.fragment || value.survivorHeard || value.essenceConsumed || value.essenceExpired || value.killRewardClaimed || value.hasEssencePosition) && !value.cleared)return false;
            if(value.permanentFallen && (!value.infected || value.committedC<CryptProgress.FallenThreshold))return false;
            if(!value.infected && (value.bp>0 || value.burstEquipped || value.echoAttuned || value.afterCheckpointUsed))return false;
            return !value.hasEssencePosition || !(float.IsNaN(value.essenceX) || float.IsInfinity(value.essenceX)
                || float.IsNaN(value.essenceY) || float.IsInfinity(value.essenceY) || float.IsNaN(value.essenceZ) || float.IsInfinity(value.essenceZ));
        }

        internal static CryptProgress ReadJournalProgress(string file)
        {
            foreach (var candidate in new[] { file, file + ".bak" })
            {
                try
                {
                    if (!File.Exists(candidate)) continue;
                    var value = JsonUtility.FromJson<CryptProgress>(File.ReadAllText(candidate));
                    if (ValidProgress(value)) return value;
                }
                catch (Exception error) when (IsStorageError(error)) { }
            }
            return null;
        }

        bool WriteProgress(CryptProgress value)
        {
            try
            {
                Directory.CreateDirectory(SaveDirectory);
                string temporary=SavePath+".tmp";
                File.WriteAllText(temporary,JsonUtility.ToJson(value,true));
                if(File.Exists(SavePath))
                {
                    // Never rotate a corrupt primary over the last readable backup.
                    bool validPrimary=false;
                    try{validPrimary=ValidProgress(JsonUtility.FromJson<CryptProgress>(File.ReadAllText(SavePath)));}
                    catch(Exception error) when(IsStorageError(error)){ }
                    File.Replace(temporary,SavePath,validPrimary?SavePath+".bak":null);
                }
                else File.Move(temporary,SavePath);
                SaveWriteFailed=false;
                SaveNotice=null;
                return true;
            }
            catch(Exception error) when(IsStorageError(error))
            {
                SaveWriteFailed=true;
                SaveNotice="PROGRESS NOT SAVED\nYour latest progress is only in this session. Check available storage, then retry saving.";
                Debug.LogWarning("Crypt save failed: "+error.Message);
                return false;
            }
        }

        public void Save()
        {
            // Includes automatic saves on exit: unreadable files require an explicit recovery decision.
            if(SaveRecoveryRequired)return;
            progress.savedHP=health?health.Health:100;
            WriteProgress(progress);
        }

        public bool Load()
        {
            bool found=false;
            foreach(string path in new[]{SavePath,SavePath+".bak"})
            {
                try
                {
                    try{File.GetAttributes(path);found=true;}
                    catch(FileNotFoundException){continue;}
                    catch(DirectoryNotFoundException){continue;}
                    var restored=JsonUtility.FromJson<CryptProgress>(File.ReadAllText(path));
                    if(!ValidProgress(restored))continue;
                    if(restored.schemaVersion==1 && (restored.cleared || restored.InCombat))restored.echoAttuned=true;
                    restored.schemaVersion=3;
                    if(restored.resumeRoom!=4 && restored.resumeRoom!=5)restored.resumeRoom=4;
                    if(!restored.echoAttuned)restored.resumeRoom=4;
                    if(restored.InCombat || restored.savedHP<=0)
                    {
                        if(restored.InCombat && restored.echoAttuned)restored.resumeRoom=5;
                        restored.Fail();
                    }
                    progress=restored;
                    progress.bp=Math.Min(progress.bp,progress.MaxBP);
                    protectedSavePath=null;SaveWriteFailed=false;
                    SaveNotice=path==SavePath?null:"SAVE RECOVERED\nYour progress was recovered from its backup.";
                    if(setPieces)setPieces.ResetTransient(true);
                    ApplyPause();
                    return true;
                }
                catch(Exception error) when(IsStorageError(error)){found=true;}
            }
            protectedSavePath=found?SavePath:null;
            SaveWriteFailed=false;
            SaveNotice=null;
            ApplyPause();
            return false;
        }

        public bool RetrySaveRecovery()
        {
            if(!SaveRecoveryRequired || !windowFocused)return false;
            bool loaded=Load();
            if(SaveRecoveryRequired)return false;
            if(!loaded)progress=new CryptProgress();
            RestoreLoadedProgress();
            return true;
        }

        public bool StartNewGameKeepingSave()
        {
            if(!SaveRecoveryRequired || !windowFocused)return false;
            try
            {
                // Copy before any replacement. Originals also remain untouched if archiving fails.
                string archive=Path.Combine(SaveDirectory,"Recovery",Guid.NewGuid().ToString("N").Substring(0,12));
                Directory.CreateDirectory(archive);
                foreach(string relative in new[]{"crypt-v1.json","crypt-v1.json.bak","crypt-v1.json.tmp","Presentations/seen-v1.json","Presentations/seen-v1.json.bak"})
                {
                    string source=Path.Combine(SaveDirectory,relative);
                    if(File.Exists(source))
                    {
                        byte[] original=File.ReadAllBytes(source);
                        string copy=Path.Combine(archive,relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(copy));
                        File.WriteAllBytes(copy,original);
                        if(!System.Linq.Enumerable.SequenceEqual(original,File.ReadAllBytes(copy)))throw new IOException("Recovery copy verification failed.");
                    }
                }
                var fresh=new CryptProgress();
                DemoAtomicFile.Write(Path.Combine(SaveDirectory,"Presentations","seen-v1.json"),"{\"ids\":[]}");
                if(!WriteProgress(fresh))return false;
                RecoveryArchive=archive;protectedSavePath=null;progress=fresh;
                RestoreLoadedProgress();
                SaveNotice="NEW GAME STARTED\nThe previous save files were kept in a recovery copy.";
                return true;
            }
            catch(Exception error) when(IsStorageError(error))
            {
                SaveWriteFailed=true;
                SaveNotice="Could not preserve the previous save. Check available storage and retry. The original files have not been replaced.";
                Debug.LogWarning("Crypt recovery failed: "+error.Message);
                return false;
            }
        }

        void RestoreLoadedProgress()
        {
            ClearBurstAim();Action=null;basicTarget=null;menu=false;CloseModal();
            burstReadyAt=regenerationReadyAt=0;navigationNoticeUntil=interruptNoticeUntil=0;
            if(setPieces)setPieces.ResetTransient(true);
            health.RestoreChapterHealth(progress.savedHP);movement.ResetAfterFailure();
            GetComponent<CryptCombatDriver>()?.HealthRestored(health.Health,true);
            SyncPresentationStore();ApplyWorld();RestoreSavedLocation();
            Notice=ProgressNotice();ApplyPause();DemoGameplayGate.DrainInput();
        }
    }
}
