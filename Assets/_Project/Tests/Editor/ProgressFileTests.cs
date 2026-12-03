using System;
using System.IO;
using NUnit.Framework;

public sealed class ProgressFileTests
{
    [Test]
    public void InterruptedProgressWriteKeepsThePreviousCharacterAndRewardsRecoverable()
    {
        string file=Path.Combine(Path.GetTempPath(),"ProjectF-progress-"+Guid.NewGuid().ToString("N")+".json");
        try
        {
            ProgressSave.WriteFile(file,new ProgressSave.Data{character="Fox",crystals=45});
            ProgressSave.WriteFile(file,new ProgressSave.Data{character="Owl",crystals=50});
            Assert.AreEqual("Owl",ProgressSave.ReadFile(file).character);
            File.WriteAllText(file,"{broken");
            Assert.IsNull(ProgressSave.ReadFile(file));
            var recovered=ProgressSave.ReadFile(file+".bak");
            Assert.AreEqual("Fox",recovered.character);
            Assert.AreEqual(45,recovered.crystals);
            ProgressSave.WriteFile(file,recovered);
            Assert.AreEqual(45,ProgressSave.ReadFile(file).crystals);
            Assert.AreEqual("Fox",ProgressSave.ReadFile(file+".bak").character);
        }
        finally {File.Delete(file);File.Delete(file+".bak");}
    }
}
