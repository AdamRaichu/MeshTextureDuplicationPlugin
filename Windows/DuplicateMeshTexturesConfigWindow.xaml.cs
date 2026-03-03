using Frosty.Controls;
using Frosty.Core;
using Frosty.Core.Viewport;
using FrostySdk.Attributes;
using FrostySdk.IO;
using FrostySdk.Managers;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;


namespace MeshTextureDuplicationPlugin.Windows
{
    public partial class DuplicateMeshTexturesConfigWindow : FrostyDockableWindow
    {
        public bool shouldDupe = false;
        public List<TextureParameterRepresentation> parameters = null;
        private List<MeshVariationMaterial> mats;
        private List<string> sectionNames;
        private EbxAssetEntry meshEntry;
        private MeshDuplicationOptions opts = new MeshDuplicationOptions();
        private DebounceDispatcher dbdp = new DebounceDispatcher();

        public DuplicateMeshTexturesConfigWindow(List<MeshVariationMaterial> _mats, EbxAssetEntry _entry, List<string> _sectionNames)
        {
            mats = _mats;
            meshEntry = _entry;
            sectionNames = _sectionNames;

            opts.Load();

            InitializeComponent();
            PatternBox.Text = opts.DefaultNamingPattern;
            GenerateRepresentations();
        }

        private void GenerateRepresentations()
        {
            int index = 0;
            List<TextureParameterRepresentation> paramList = new List<TextureParameterRepresentation>();
            List<string> existingPaths = new List<string>();
            List<int> existingPathsIndexes = new List<int>();
            // preserve the previous list so we can keep any locked target names
            List<TextureParameterRepresentation> oldList = TexturesList.ItemsSource as List<TextureParameterRepresentation>;

            for (var i = 0; i < mats.Count; i++)
            {
                MeshVariationMaterial mvm = mats[i];
                string sectionName = sectionNames[i];
                // We then use its texture params as the texture params in the variation
                foreach (dynamic texParam in (dynamic)mvm.TextureParameters)
                {
                    TextureParameterRepresentation texParamRep = new TextureParameterRepresentation();

                    texParamRep.ParameterName = texParam.ParameterName;

                    EbxAssetEntry texEntry = App.AssetManager.GetEbxEntry(texParam.Value.External.FileGuid);
                    texParamRep.TextureName = texEntry.Filename;
                    texParamRep.OriginalTextureEntry = texEntry;

                    string[] underscoreSplit = texEntry.Filename.Split('_');
                    string suffix = "";
                    List<string> suffixBlacklist = new List<string>() { "T", "SP", "01", "02", "03", "04", "05" };
                    foreach (string s in underscoreSplit)
                    {
                        if (s.Equals(s.ToUpper()) && !suffixBlacklist.Contains(s))
                        {
                            suffix += "_" + s;
                        } else
                        {
                            suffix = "";
                        }
                    }
                    texParamRep.SuffixGuess = suffix;

                    texParamRep.MaterialId = sectionName;

                    string computedTargetName = GetPathForParam(sectionName, texParam.ParameterName, texEntry.Filename, index, suffix);

                    // try to find an existing representation from before regenerating
                    TextureParameterRepresentation existing = null;
                    if (oldList != null)
                        existing = oldList.FirstOrDefault(p => p.Index == index);

                    if (existing != null && existing.IsLocked)
                    {
                        // preserve locked target name and interaction flags
                        texParamRep.TargetName = existing.TargetName;
                        texParamRep.IsLocked = true;
                        texParamRep.Allowed = existing.Allowed;
                        texParamRep.Enabled = existing.Enabled;

                        // still register this original path so duplicates are detected later
                        if (!existingPaths.Contains(texEntry.Name))
                        {
                            existingPaths.Add(texEntry.Name);
                            existingPathsIndexes.Add(index);
                        }
                    }
                    else
                    {
                        if (existingPaths.Contains(texEntry.Name))
                        {
                            texParamRep.TargetName = $"(referenced by index {existingPathsIndexes[existingPaths.IndexOf(texEntry.Name)]})";
                            texParamRep.Allowed = false;
                            texParamRep.Enabled = false;
                        }
                        else
                        {
                            existingPaths.Add(texEntry.Name);
                            existingPathsIndexes.Add(index);
                            texParamRep.TargetName = computedTargetName;
                        }
                    }

                    texParamRep.Index = index;

                    paramList.Add(texParamRep);
                    index++;
                }
            }
            TexturesList.ItemsSource = paramList;
        }

        private string GetPathForParam(string matId, string paramName, string texName, int index, string suffix) {
            return PatternBox.Text
                .Replace("{MatId}", matId)
                .Replace("{ParamName}", paramName)
                .Replace("{TextureName}", texName)
                .Replace("{Index}", index.ToString())
                .Replace("{Suffix}", suffix);
        }

        private void DupeButton_OnClick(object sender, RoutedEventArgs e)
        {
            shouldDupe = true;
            parameters = TexturesList.ItemsSource as List<TextureParameterRepresentation>;
            Close();
        }

        private void CancelButton_OnClick(object sender, RoutedEventArgs e)
        {
            shouldDupe = false;
            Close();
        }

        private void SaveButton_OnClick(object sender, RoutedEventArgs e)
        {
            opts.Save();
        }

        private void PatternBox_KeyUp(object sender, RoutedEventArgs e)
        {
            DupeButton.IsEnabled = false;
            dbdp.Debounce(300, (_) =>
            {
                GenerateRepresentations();
                string oldValue = opts.DefaultNamingPattern;
                opts.DefaultNamingPattern = PatternBox.Text;
                bool isValid = opts.Validate();
                SavePatternButton.IsEnabled = isValid;
                DupeButton.IsEnabled = isValid;
            });
        }

        private void SelectAllButton_OnClick(object sender, RoutedEventArgs e)
        {
            SetAllDupeCheckboxValuesTo(true);
        }

        private void DeselectAllButton_OnClick(object sender, RoutedEventArgs e)
        {
            SetAllDupeCheckboxValuesTo(false);
        }

        private void SetAllDupeCheckboxValuesTo(bool value)
        {
            List<TextureParameterRepresentation> paramList = TexturesList.ItemsSource as List<TextureParameterRepresentation>;
            foreach (TextureParameterRepresentation param in paramList)
            {
                if (param.Allowed)
                {
                    param.Enabled = value;
                }
            }
            TexturesList.ItemsSource = null;
            TexturesList.ItemsSource = paramList;
        }

        private void SetAllLockCheckboxValuesTo(bool value)
        {
            List<TextureParameterRepresentation> paramList = TexturesList.ItemsSource as List<TextureParameterRepresentation>;
            foreach (TextureParameterRepresentation param in paramList)
            {
                if (param.Allowed)
                {
                    param.IsLocked = value;
                }
            }
            TexturesList.ItemsSource = null;
            TexturesList.ItemsSource = paramList;
        }

        private void LockCheckBox_CheckedOrUnchecked(object sender, RoutedEventArgs e)
        {
            List<TextureParameterRepresentation> paramList = TexturesList.ItemsSource as List<TextureParameterRepresentation>;
            CheckBox cb = sender as CheckBox;
            //TextureParameterRepresentation param = cb.DataContext as TextureParameterRepresentation;
            //App.Logger.Log(param.ToString());
            TexturesList.ItemsSource = null;
            TexturesList.ItemsSource = paramList;
        }

        private void LockAllButton_OnClick(object sender, RoutedEventArgs e)
        {
            SetAllLockCheckboxValuesTo(true);
        }

        private void UnlockAllButton_OnClick(object sender, RoutedEventArgs e)
        {
            SetAllLockCheckboxValuesTo(false);
        }
    }

    public class TextureParameterRepresentation
    {
        // If the texture should be duplicated or not
        // IMPORTANT: This is NOT the value used to control if the checkbox is interactable.
        public bool Enabled { get; set; } = true;
        public string MaterialId { get; set; } = "materialname";
        public string ParameterName { get; set; } = "param";
        // Old filename
        public string TextureName { get; set; } = "texturename";
        // new path
        public string TargetName { get; set; } = "desiredpath";
        public int Index { get; set; } = -1;
        // If the user is allowed to change the value of the checkbox
        public bool Allowed { get; set; } = true;
        public EbxAssetEntry OriginalTextureEntry { get; set; }
        public string SuffixGuess { get; set; }  = "";
        public bool IsLocked { get; set; }  = false;
        // Negative naming because bindings are annoying
        public bool AllowEditingTargetPath { get { return Allowed && !IsLocked; } }

        public override string ToString()
        {
            return "TextureParameterRepresentation[MaterialId: " + MaterialId + ", ParameterName: " + ParameterName + ", TextureName: " + TextureName + ", TargetName: " + TargetName + ", Allowed: " + Allowed + "]";
        }
    }
}
