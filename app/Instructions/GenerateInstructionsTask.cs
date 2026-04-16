using Nevnet.Sitecore.Migration.Source;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Instructions
{
    internal class GenerateInstructionsTask
    {
        private static string downloadHost = string.Empty;

        public static async Task Run(string sourceYamlRootPath, string fileName, string downloadHostValue = null, string indexFilePath = null)
        {
            downloadHost = downloadHostValue ?? string.Empty;

            var sourceRepository = string.IsNullOrWhiteSpace(indexFilePath)
                ? new YamlSourceRepository(sourceYamlRootPath)
                : YamlSourceRepository.FromIndex(indexFilePath);

            // Lookups
            // ... User to supply their own mapping data structures here for use in the fluent interface below

            Console.WriteLine(string.IsNullOrWhiteSpace(indexFilePath)
                ? $"Loaded {sourceRepository.ItemCount} YAML source items from {sourceYamlRootPath}."
                : $"Loaded {sourceRepository.ItemCount} YAML source items from index {indexFilePath}.");

            var instructions = new InstructionGenerator(sourceRepository)

            #region Fluent Interface
                // Test
                .Path("/sitecore/templates/Project/mgic")
                .RootAndDescendants()
                .When(i => i.Name.StartsWith("T"))
                .Then(i => CreateItem(i))

                //// Announcements
                //.Path("/sitecore/content/myTCW/Announcements").RootAndDescendants()
                //.When((i, r) => i == r.RootItem)
                //    .Then(i => CreateItem(i, parentId: myTcwPages["Communications"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Parent.Name == "Announcements" && int.Parse(i.Name) >= 2022)
                //    .Then(i => CreateItem(i, templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.TemplateName == "News Item" && int.Parse(i.Parent.Name) >= 2022)
                //    .Then(i => CreateItem(i, templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))

                //// Fresh Faces
                //.Path("/sitecore/content/myTCW/Fresh Faces").RootAndDescendants()
                //.When((i, r) => i == r.RootItem)
                //    .Then(i => CreateItem(i, parentId: myTcwPages["Communications"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.TemplateName == "News Item")
                //    .Then(i => CreateItem(i, templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))

                //// Monday Markets
                //.Path("/sitecore/content/myTCW/General/Monday Markets Call").RootOnly()
                //    .Then(i => CreateItem(i, parentId: myTcwPages["Communications"], templateId: myTcwBranches["D"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))

                //// Company Info
                //.Path("/sitecore/content/myTCW/Company Info").RootOnly()
                //    .Then(i => CreateItem(i, name: "Company", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //    // About TCW
                //    .Then(i => CreateItem(i, itemId: myTcwPages["About"], name: "About", parentId: i.ID.ToString(), templateId: myTcwBranches["A"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["About"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // Leadership and Strategy
                //    .Then((i, r) => CreateItem(i, itemId: myTcwPages["LeadershipStrategy"], name: "Leadership Strategy", parentId: r.RootItem.ID.ToString(), templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["LeadershipStrategy"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // Mission and Core Values
                //    .Then((i, r) => CreateItem(i, itemId: myTcwPages["MissionValues"], name: "Mission Values", parentId: r.RootItem.ID.ToString(), templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["MissionValues"], fields: new FieldContainer().EnsureVersion("en", 1)))

                //// HR
                //.Path("/sitecore/content/myTCW/Departments/Human-Resources").RootOnly()
                //    .Then((i, r) => CreateItem(i, name: "HR", parentId: r.RootItem.Parent.Parent.ID.ToString(), templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)

                //// Life Career
                //.Path("/sitecore/content/myTCW/Life Career").RootOnly()
                //    .Then(i => CreateItem(i, parentId: "{030B597F-199E-4338-A728-605DF14DC6AC}", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))

                //// HR
                //.Path("/sitecore/content/myTCW/Departments/Human-Resources").DescendantsOnly()
                //.When((i, r) => i == r.RootItem)
                //    .Then((i, r) => CreateItem(i, name: "HR", parentId: r.RootItem.Parent.Parent.ID.ToString(), templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                ////Profit Sharing
                //.When(i => i.Name == "Profit Sharing and Savings Plan" && i.TemplateName == "Page")
                //    .Then(i => CreateItem(i, name: "401k", parentId: i.Parent.Children["Employee Benefits"].ID.ToString(), templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Name == "Employee Benefits" && i.TemplateName == "Page")
                //    // Benefits
                //    .Then(i => CreateItem(i, name: "Benefits", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    // All Benefits
                //    .Then(i => CreateItem(i, itemId: myTcwPages["AllBenefits"], name: "All", parentId: i.ID.ToString(), templateId: myTcwBranches["D"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["AllBenefits"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // Labor Laws
                //.When(i => i.Name == "Labor Law Posters" && i.TemplateName == "Page")
                //    .Then(i => CreateItem(i, name: "Labor Laws", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    // University
                //.When(i => i.Name == "TCW University" && i.TemplateName == "Page")
                //    .Then(i => CreateItem(i, name: "TCW University", parentId: myTcwPages["LifeCareers"], templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)

                //.Path("/sitecore/content/myTCW/Life Career").ChildrenOnly()
                //// Perks
                //.When(i => i.Name == "TCW Perks" && i.TemplateName == "Site Section")
                //    .Then(i => CreateItem(i, name: "Perks", parentId: i.Parent.Parent.Children["Departments"].Children["Human-Resources"].Children["Employee Benefits"].ID.ToString(), templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //// Payroll
                //.When(i => i.Name == "Payroll" && i.TemplateName == "Site Section")
                //    .Then(i => CreateItem(i, parentId: i.Parent.Parent.Children["Departments"].Children["Human-Resources"].ID.ToString(), templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //// Onboarding
                //.When(i => i.Name == "First Day" && i.TemplateName == "Site Section")
                //    .Then(i => CreateItem(i, name: "Onboarding", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)

                //.Path("/sitecore/content/myTCW/General").ChildrenOnly()
                //// Online Subscriptions
                //.When(i => i.Paths.FullPath.EndsWith("General/Online Subscriptions"))
                //    .Then(i => CreateItem(i, parentId: i.Parent.Parent.Children["Departments"].Children["Human-Resources"].Children["Employee Benefits"].ID.ToString(), templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))

                //// Policies
                //.Path("/sitecore/content/myTCW/Policies-Procedures").RootAndDescendants()
                //.When((i, r) => i == r.RootItem)
                //    .Then(i => CreateItem(i, name: "Policies", templateId: myTcwBranches["A"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Client-Intake-Policy"))
                //    .Then(i => CreateItem(i, name: "Client Intake", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Code-of-Ethics"))
                //    .Then(i => CreateItem(i, name: "Code of Ethics", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Corporate-Operational-Policies"))
                //    .Then(i => CreateItem(i, name: "Corporate Operational", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Private Credit Fund Policies"))
                //    .Then(i => CreateItem(i, name: "Private Credit", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Employee-Handbook"))
                //    .Then(i => CreateItem(i, name: "Employee Handbook", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Marketing-Communications-Policy"))
                //    .Then(i => CreateItem(i, name: "Marketing Comms", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Portfolio-Management-Policy"))
                //    .Then(i => CreateItem(i, name: "Portfolio Management", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Privacy-Policy"))
                //    .Then(i => CreateItem(i, name: "Privacy", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Registered-Investment-Company-Policies"))
                //    .Then(i => CreateItem(i, name: "Registered Investment", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW-Funds-Distributors-Written-Supervisory-Procedures"))
                //    .Then(i => CreateItem(i, name: "Distributor Procedures", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Trading-Brokerage-Policy"))
                //    .Then(i => CreateItem(i, name: "Trading Brokerage", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW Asset Management Limited"))
                //    .Then(i => CreateItem(i, name: "Asset Limited", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW Australia Compliance Manual"))
                //    .Then(i => CreateItem(i, name: "Australia", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW Europe Compliance Policy"))
                //    .Then(i => CreateItem(i, name: "Europe", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW Italy Compliance Manual"))
                //    .Then(i => CreateItem(i, name: "Italy", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW Asia Limited Policy"))
                //    .Then(i => CreateItem(i, name: "Asia", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW Japan Ltd Policies"))
                //    .Then(i => CreateItem(i, name: "Japan", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW Singapore Policy"))
                //    .Then(i => CreateItem(i, name: "Singapore", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/TCW Funds Luxembourg UCITS Policy"))
                //    .Then(i => CreateItem(i, name: "Luxembourg", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Policies-Procedures/Desktop Manuals"))
                //    .Then(i => CreateItem(i, name: "Manuals", templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)

                //// Resources
                //.Path("/sitecore/content/myTCW").RootAndDescendants()
                //.When((i, r) => i == r.RootItem)
                //    // Data Center
                //    .Then(i => CreateItem(i, itemId: myTcwPages["DataCenter"], name: "Data Center", parentId: myTcwPages["Resources"], templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["DataCenter"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // Data Center / Analytics
                //    .Then(i => CreateItem(i, itemId: myTcwPages["Analytics"], name: "Analytics", parentId: myTcwPages["DataCenter"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["Analytics"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // Procurement
                //    .Then(i => CreateItem(i, itemId: myTcwPages["Procurement"], name: "Procurement", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["Procurement"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // AI Hub
                //    .Then(i => CreateItem(i, itemId: myTcwPages["AIHub"], name: "AI Hub", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["AIHub"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // Multimedia Hub
                //    .Then(i => CreateItem(i, itemId: myTcwPages["Media"], name: "Media", parentId: myTcwPages["Resources"], templateId: myTcwBranches["A"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["Media"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // Form Center
                //    .Then(i => CreateItem(i, itemId: myTcwPages["Forms"], name: "Forms", parentId: myTcwPages["DataCenter"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["Forms"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //    // Design Hub
                //    .Then(i => CreateItem(i, itemId: myTcwPages["DesignHub"], name: "Forms", parentId: myTcwPages["Resources"], templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, itemId: myTcwPages["DesignHub"], fields: new FieldContainer().EnsureVersion("en", 1)))
                //.When(i => i.Paths.FullPath.EndsWith("Departments/Facilities"))
                //    .Then(i => CreateItem(i, name: "Facilities", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Paths.FullPath.EndsWith("General/Emergency Procedures"))
                //    .Then(i => CreateItem(i, name: "Emergency Procedures", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Paths.FullPath.EndsWith("Life Career/Travel and Expenses"))
                //    .Then(i => CreateItem(i, name: "Travel Expenses", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Paths.FullPath.EndsWith("Departments/Legal-Compliance"))
                //    .Then(i => CreateItem(i, name: "Legal Compliance", parentId: myTcwPages["Resources"], templateId: myTcwBranches["A"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Paths.FullPath.EndsWith("Departments/Meetings-Events"))
                //    .Then(i => CreateItem(i, name: "Meetings Events", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Paths.FullPath.EndsWith("Departments/Human-Resources/TCW Office Holiday Schedules"))
                //    .Then(i => CreateItem(i, name: "Office Holidays", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Departments/Engineering Solutions/Hearsay"))
                //    .Then(i => CreateItem(i, name: "Hearsay", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Departments/Engineering Solutions/Email Signatures"))
                //    .Then(i => CreateItem(i, name: "Email Signatures", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //.When(i => i.Paths.FullPath.EndsWith("Departments/Engineering Solutions"))
                //    .Then(i => CreateItem(i, name: "Helpdesk", parentId: myTcwPages["Resources"], templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Paths.FullPath.EndsWith("General/Online Applications"))
                //    .Then(i => CreateItem(i, name: "Online Applications", parentId: myTcwPages["Resources"], templateId: myTcwBranches["B"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)
                //.When(i => i.Paths.FullPath.EndsWith("Departments/Equity-Research"))
                //    .Then(i => CreateItem(i, name: "Equity Research", parentId: myTcwPages["Resources"], templateId: myTcwBranches["C"]))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //    .Then(i => UpdateFields(i, itemId: $"{i.ID}/Data/Article RTE", fields: i.GetFields(fieldNames: new[] { "Description" }, renameFields: new() { ["Description"] = "Content" })))
                //    .Then(HandleMyTcwLeftSections)


                //// Modules
                //.Path("/sitecore/content/myTCW/myTCW Content Library/Modules/myTCW").RootAndDescendants()
                //.When((i,r) => i == r.RootItem)
                //    .Then(i => CreateItem(i, name: "Modules", parentId: "{B64EE1BE-815F-4087-BABE-995B207C0B9B}", templateId: TemplateIDs.Folder.ToString()))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //.When(i => i.TemplateName == "Modules Folder")
                //    .Then(i => CreateItem(i, templateId: TemplateIDs.Folder.ToString()))
                //    .Then(i => UpdateFields(i, i.GetFields(Helpers.SystemFields)))
                //.When(i => i.TemplateName == "Generic Module")
                //    .Then(i => CreateItem(i, templateId: "{B8E61A45-8F7A-43CC-8581-C7FA90852997}"))
                //    .Then(i => UpdateFields(i, i.GetFields(fieldNames: new[] { "Body" }.AddDefaultSystemFields(), renameFields: new() { ["Body"] = "Content" })))

            #endregion

            #region TCW
                //.Path("/sitecore/media library/Assets/myTCW ONLY")
                //  .DescendantsOnly()
                //  .Then(i => RenameItem(i, i.Name))

                //.Path("/sitecore/media library/Downloads/myTCW")
                //  .DescendantsOnly()
                //  .Then(i => RenameItem(i, i.Name))

                //// Media Library - Assets
                //.Path("/sitecore/media library/Assets")
                //  .DescendantsOnly()
                //  .When(i => !disallowedPathPrefixes.Any(prefix => i.Paths.FullPath.StartsWith(prefix)))
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, i.GetFields(
                //      downloadHost: downloadHost,
                //      renameFields: new()
                //      {
                //          ["Locations"] = "Countries"
                //      }
                //  )))

                //// Media Library - Downloads
                //.Path("/sitecore/media library/Downloads")
                //  .DescendantsOnly()
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, () =>
                //  {
                //      var fields = i.GetFields(
                //          downloadHost: downloadHost,
                //          renameFields: new()
                //          {
                //              ["Locations"] = "Countries"
                //          });
                //      foreach (var lang in fields.Versioned)
                //          foreach (var ver in lang.Value)
                //          {
                //              ver.Value.TryGetValue("Related Funds", out var relatedFunds);
                //              ver.Value.TryGetValue("Related ETFs", out var relatedETFs);
                //              if (!string.IsNullOrWhiteSpace(relatedETFs))
                //                  relatedETFs = string.Join("|", relatedETFs.Split('|').Select(etf => Helpers.GenerateId($"Product-ETF-Master-{i.Database.GetItem(ID.Parse(etf))["Symbol"]}").ToString("B").ToUpper()));
                //              relatedFunds = string.Join("|", relatedFunds, relatedETFs).TrimEnd('|');
                //              if (!string.IsNullOrWhiteSpace(relatedFunds))
                //                  ver.Value["Related Funds"] = relatedFunds;

                //              ver.Value.Remove("Related ETFs");
                //          }

                //      return fields;
                //  }))

                //////Insights Folders -Change to regular folders
                //.Path("/sitecore/content/TCW Dotcom/Insights")
                //  .ChildrenOnly()
                //  .When(i => i.TemplateID == ID.Parse("{A9BFC301-D68F-467B-9F49-8E31C093DCFB}"))
                //  .Then(i => CreateItem(i, templateId: Guid.Parse("{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}").ToString("B").ToUpper()))
                //  .Then(i => ChangeTemplate(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, new FieldContainer().EnsureVersion("en", 1)))

                ////Insights
                //.Path("/sitecore/content/TCW Dotcom/Insights")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{3F60E979-9EB9-4FCC-9D10-303271B8AD3C}"))
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => HandleInsight(i, defaultDevice))

                //// Newsroom Folders - Create year folders
                //.Path("/sitecore/content/TCW Dotcom/Our Firm/Newsroom")
                //  .DescendantsOnly()
                //  .When(i => i.Name != "Media" && i.Name != "Press" && (i.TemplateID == ID.Parse("{8B5EC679-88EF-497C-95C4-24E384F72DB7}") || i.TemplateID == ID.Parse("{68673B05-7039-4648-AEDA-2F32ABE8CD58}")))
                //  .Then(i => CreateItem(i,
                //      itemId: Helpers.GenerateId($"Newsroom-{i.Name}").ToString("B").ToUpper(),
                //      parentId: "{C5BB0728-57AB-459A-9344-0F80CB01D8B9}",
                //      templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  //.Then(i => ChangeTemplate(i, itemId: Helpers.GenerateId($"Newsroom-{i.Name}"), templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  //.Then(i => ResetVersions(i, itemId: Helpers.GenerateId($"Newsroom-{i.Name}")))
                //  .Then(i => UpdateFields(i, new FieldContainer().EnsureVersion("en", 1), itemId: Helpers.GenerateId($"Newsroom-{i.Name}").ToString("B").ToUpper()))

                //// One-off disclosures
                //.Path("/sitecore/content/TCW Dotcom")
                //    .ChildrenOnly()
                //    .When(i => i.Name.StartsWith("Disclosure"))
                //    .Then(i => CreateItem(i, parentId: "{88274B99-ABF2-45B9-BCBE-0EDB3655F6CE}"))
                //    .Then(i => UpdateFields(i, new FieldContainer().EnsureVersion("en", 1)))

                //// Newsroom - Media
                //.Path("/sitecore/content/TCW Dotcom/Our Firm/Newsroom/Media")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{3B3E590D-C52E-42D0-AB5F-02A416861353}"))
                //  .Then(i => CreateItem(i, parentId: Helpers.GenerateId($"Newsroom-{i.Parent.Name}").ToString()))
                //  .Then(i => MoveItem(i, parentId: Helpers.GenerateId($"Newsroom-{i.Parent.Name}").ToString()))
                //  //.Then(ResetVersions)
                //  .Then(i => HandleNewsMedia(i, defaultDevice))
                //// Newsroom - Press
                //.Path("/sitecore/content/TCW Dotcom/Our Firm/Newsroom/Press")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{FDC0A22B-9027-4B6D-8C3B-107583CC6FEF}"))
                //  .Then(i => CreateItem(i, parentId: Helpers.GenerateId($"Newsroom-{i.Parent.Name}").ToString()))
                //  .Then(i => MoveItem(i, parentId: Helpers.GenerateId($"Newsroom-{i.Parent.Name}").ToString()))
                //  //.Then(ResetVersions)
                //  .Then(HandleNewsPress)

                ////// Videos Folders
                //.Path("/sitecore/content/TCW Dotcom/Data/Components/Video")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{A1D2B3F6-68D8-4C50-9B70-20D18DEE1EC4}"))
                //  .Then(i => CreateItem(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  .Then(i => ChangeTemplate(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, new FieldContainer().EnsureVersion("en", 1)))
                //// Videos
                //.Path("/sitecore/content/TCW Dotcom/Data/Components/Video")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{E0742D72-36B4-4685-858A-C5E3F00AE71A}"))
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, i.GetFields()))

                ////// RTE
                //.Path("/sitecore/content/TCW Dotcom/Data/Components/RTE")
                //  .RootAndDescendants()
                //  // RTE root folder
                //  .When(i => i.ID == ID.Parse("{A1D82787-2C63-48F1-B0B2-26A580D3C001}"))
                //  .Then(i => MoveItem(i, parentId: "{C4B06D29-F5CF-4473-82D5-724749B4E25E}"))
                //  // RTE Folders to regular folders
                //  .When(i => i.TemplateID == ID.Parse("{11BC3662-D7B7-4338-8FF2-A6648AA6EDD7}"))
                //  .Then(i => CreateItem(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  .Then(i => ChangeTemplate(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, new FieldContainer().EnsureVersion("en", 1)))
                //  // RTE Items
                //  .When(i => i.TemplateID == ID.Parse("{90BD7AB2-A71F-44C4-84D5-203D7D180DB7}"))
                //  .Then(i => CreateItem(i, templateId: "{B8E61A45-8F7A-43CC-8581-C7FA90852997}"))
                //  .Then(i => ChangeTemplate(i, templateId: "{B8E61A45-8F7A-43CC-8581-C7FA90852997}"))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, i.GetFields(renameFields: new()
                //  {
                //      ["Body"] = "Content"
                //  })))


                ////// Lookup Template
                //////.Path("/sitecore/templates/User Defined/TCW/Dotcom/Settings/Lookups/Lookup")
                //////  .DescendantsOnly()
                //////  .When(i => i.Name != "__Standard Values")
                //////  .Then(i => CreateItem(i))
                //////  .Then(i => UpdateFields(i, i.GetFields()))
                //////.Path("/sitecore/templates/User Defined/TCW/Dotcom/Settings/Lookups/Lookup/__Standard Values")
                //////  .RootOnly()
                //////  .Then(i => CreateItem(i))
                //////  .Then(i => UpdateFields(i, i.GetFields()))

                ////// Site Label Folders
                //.Path("/sitecore/content/TCW Dotcom/Data/Lookups/Site Labels")
                //  .RootAndDescendants()
                //  .When(i => i.TemplateID == ID.Parse("{BB011016-09C5-48F4-A270-815D245C8DA8}"))
                //  .Then(i => CreateItem(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  .Then(i => ChangeTemplate(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, new FieldContainer().EnsureVersion("en", 1)))

                //////Site Labels
                //.Path("/sitecore/content/TCW Dotcom/Data/Lookups/Site Labels")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{C54838A9-4980-4E74-8D4D-286CBDBF3279}"))
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, i.GetFields(fieldNames: new[] {
                //          "Lookup Text",
                //          "Lookup Description",
                //          "Lookup Code"
                //      }.AddDefaultSystemFields())))

                ////// Bios
                //.Path("/sitecore/content/TCW Dotcom/Our Firm/Our People")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{C73709AA-D9F2-44A5-95CE-CE3AB951275F}"))
                //  .Then(i => CreateItem(i, parentId: "{5615E558-7CE5-4297-B223-272E0E4B043A}"))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, i.GetFields(renameFields: new()
                //  {
                //      ["Locations"] = "Countries"
                //  })))

                ////// Article Types
                //.Path("/sitecore/content/TCW Dotcom/Data/Lookups/Article Types")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{8EE648BE-DBCB-4530-B50A-1EB9DACBCD86}"))
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i))

                //// Share Class Types
                //.Path("/sitecore/content/TCW Dotcom/Data/Products/Share Class Types")
                //  .DescendantsOnly()
                //  .When(i => i.TemplateID == ID.Parse("{C0A69403-4288-464A-9836-D3C8FADADAFE}"))
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i, i.GetFields().SetVersioned("__Workflow state", "{D1171A9F-8C79-4705-BCAF-7F450B0695CD}")))

                ////// Footnotes
                //.Path("/sitecore/content/TCW Dotcom/Data/Lookups/Footnotes")
                //  .DescendantsOnly()
                //  // Footnote Folders
                //  .When(i => i.TemplateID == ID.Parse("{0990619C-8B7B-434A-8814-10A1AD101409}"))
                //  .Then(i => CreateItem(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}")) // Change to regular folder
                //                                                                                  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i))
                //  // Footnote Items
                //  .When(i => i.TemplateID == ID.Parse("{39C29E67-47D9-449C-874A-47CFB9C384B0}"))
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i))

                ////// Footnote Lists
                //.Path("/sitecore/content/TCW Dotcom/Data/Components/Footnote Lists")
                //  .DescendantsOnly()
                //  // Footnote List Folders
                //  .When(i => i.TemplateID == ID.Parse("{DA24E71C-3828-4BBB-ADA1-9C2C6BE220A7}"))
                //  .Then(i => CreateItem(i, templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}")) // Change to regular folder
                //                                                                                  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i))
                //  // Footnote List Items
                //  .When(i => i.TemplateID == ID.Parse("{DB1FF997-D17F-49C8-83E1-097A7E55F9CC}"))
                //  .Then(i => CreateItem(i))
                //  //.Then(ResetVersions)
                //  .Then(i => UpdateFields(i))

                ////// Document Type Categories
                //.Path("/sitecore/content/TCW Dotcom/Data/Lookups/Document Type Categories")
                //  .RootAndDescendants()
                //  // Document Type Category Folders
                //  .When(i => i.TemplateID == ID.Parse("{C007DC7B-241E-43F2-AE43-5070044B94DF}"))
                //  .Then((i, r) => CreateItem(i, parentId: (i == r.RootItem ? "{415089A6-F89D-4A67-9CDC-74178B0973C9}" : i.ParentID.ToString()), templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}")) // Change to regular folder
                //  .Then(i => ChangeTemplate(i, "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  .Then(i => UpdateFields(i, new FieldContainer().EnsureVersion("en", 1)))
                //  // Document Type Category
                //  .When(i => i.TemplateID == ID.Parse("{EE5BDAF3-9270-4A99-B3EA-B620C13C8A32}"))
                //  .Then(i => CreateItem(i))
                //  .Then(i => UpdateFields(i))

                ////// Document Types
                //.Path("/sitecore/content/TCW Dotcom/Data/Lookups/Document Types")
                //  .RootAndDescendants()
                //  // Document Type Folders
                //  .When(i => i.TemplateID == ID.Parse("{2EB9A718-A68E-4368-A1C2-AE9B3568690D}"))
                //  .Then((i, r) => CreateItem(i, parentId: (i == r.RootItem ? "{415089A6-F89D-4A67-9CDC-74178B0973C9}" : i.ParentID.ToString()), templateId: "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}")) // Change to regular folder
                //  .Then(i => ChangeTemplate(i, "{A87A00B1-E6DB-45AB-8B54-636FEC3B5523}"))
                //  .Then(i => UpdateFields(i, new FieldContainer().EnsureVersion("en", 1)))
                //  // Document Type
                //  .When(i => i.TemplateID == ID.Parse("{E58D3590-F137-492D-909F-2F2203295721}"))
                //  .Then(i => CreateItem(i))
                //  .Then(i => UpdateFields(i))

                ////// Products - Markets lookup
                //.Path("/sitecore/content/TCW Dotcom/Data/Products/Product Markets")
                //.RootAndDescendants()
                //.Then(i => CreateItem(i))
                ////.Then(ResetVersions)
                //.Then(i => UpdateFields(i))

                ////// Products - Data - ETFs
                //.Path("/sitecore/content/TCW Dotcom/Data/Products/ETFs")
                //.DescendantsOnly()
                //.When(i => i.TemplateID == ID.Parse("{48FF3797-4F70-4732-8189-E7AB8C30F2B2}"))
                //.Then(i => CreateItem(i,
                //    name: i["Fund Name"],
                //    itemId: Helpers.GenerateId($"Product-ETF-Master-{i["Symbol"]}").ToString("B").ToUpper(),
                //    parentId: "{56598CD7-4561-4ADE-A5B1-891F6A039A45}",
                //    templateId: "{48FF3797-4F70-4732-8189-E7AB8C30F2B2}"
                //))
                ////.Then(i => ResetVersions(i, itemId: Helpers.GenerateId($"Product-ETF-Master-{i["Symbol"]}").ToString("B").ToUpper()))
                //.Then(i => UpdateFields(i,
                //    itemId: Helpers.GenerateId($"Product-ETF-Master-{i["Symbol"]}").ToString("B").ToUpper(),
                //    fields: i.GetFields(fieldNames: new[] {
                //        "Fund Name",
                //        "Fund Family",
                //        "Fund Number",
                //        "Asset Class",
                //        "Investment Team",
                //        "Hide NAV",
                //        "Hide AUM",
                //        "Distribution Precision",
                //        "Product Market"
                //    }.AddDefaultSystemFields())
                //    //.SetShared("Product Type", "{207EDA3D-A70E-4174-9C95-89C5985604C6}")
                //    .SetShared("Fund Number", i["Fund Number"].Replace("SMS", string.Empty))
                //))
                //.Then(i => CreateItem(i,
                //    name: $"{i["Symbol"]} - I",
                //    parentId: Helpers.GenerateId($"Product-ETF-Master-{i["Symbol"]}").ToString("B").ToUpper(),
                //    templateId: "{B4868FA9-81CC-433E-8C32-C12942DBDF58}"))
                ////.Then(ResetVersions)
                //.Then(i => UpdateFields(i,
                //    fields: i.GetFields(fieldNames: new[] {
                //        "Symbol",
                //        "CUSIP",
                //        "ISIN",
                //        "Share Class Type",
                //        "Description",
                //        "Currency",
                //        "Expense Ratio As Of Date",
                //        "Expense Ratio Gross",
                //        "Expense Ratio Net",
                //        "Total Expense Ratio",
                //        "Minimum Investment",
                //        "Performance Fee",
                //        "Maximum Subscription Fee",
                //        "Redemption Fee",
                //        "Short Term Capital Gains",
                //        "Long Term Capital Gains",
                //        "Record Date",
                //        "Ex Date",
                //        "Pay Date",
                //        "Is Estimate",
                //        "Distribution Frequency",
                //        "Show Risk Return Index",
                //        "Performance Source"
                //    }.AddDefaultSystemFields(), renameFields: new() { ["Currency"] = "Retail Currency Code" })
                //    .SetShared("Product Master", Helpers.GenerateId($"Product-ETF-Master-{i["Symbol"]}").ToString("B").ToUpper())
                //))

                ////// Products - Data - Funds
                //.Path("/sitecore/content/TCW Dotcom/Data/Products/Funds")
                //.DescendantsOnly()
                //.When(i => i.TemplateID == ID.Parse("{D675F781-0007-49EB-8C28-9C7BEDDAB41C}"))
                //.Then(i => CreateItem(i))
                //    //.Then(ResetVersions)
                //    .Then(i => UpdateFields(i,
                //        fields: i.GetFields(fieldNames: new[] {
                //            "Fund Name",
                //            "Fund Family",
                //            "Fund Number",
                //            "Asset Class",
                //            "Investment Team",
                //            "Hide NAV",
                //            "Hide AUM",
                //            "Distribution Precision",
                //            "Product Market",
                //            "Hide Daily Return"
                //        }.AddDefaultSystemFields())
                //        .SetShared("Fund Number", i["Fund Number"].Replace("SMS", string.Empty))
                //    ))
                //.When(i => i.TemplateID == ID.Parse("{9A23E4A3-B7D8-4CA2-9DE9-2D454AAA4FD6}"))
                //    .Then(i => CreateItem(i))
                //    //.Then(ResetVersions)
                //    .Then(i => UpdateFields(i,
                //        fields: i.GetFields(fieldNames: new[] {
                //            "Symbol",
                //            "CUSIP",
                //            "ISIN",
                //            "Share Class Type",
                //            "Description",
                //            "Currency",
                //            "Expense Ratio As Of Date",
                //            "Expense Ratio Gross",
                //            "Expense Ratio Net",
                //            "Total Expense Ratio",
                //            "Minimum Investment",
                //            "Performance Fee",
                //            "Maximum Subscription Fee",
                //            "Redemption Fee",
                //            "Short Term Capital Gains",
                //            "Long Term Capital Gains",
                //            "Record Date",
                //            "Ex Date",
                //            "Pay Date",
                //            "Is Estimate",
                //            "Show Risk Return Index"
                //        }.AddDefaultSystemFields(), renameFields: new() { ["Currency"] = "Retail Currency Code" })
                //        .SetShared("Product Master", i.ParentID.ToString())
                //    ))

                //// Products - Pages - Funds
                //// Promote Fund pages to Product folders
                //.Path("/sitecore/content/TCW Dotcom/Products")
                //.DescendantsOnly()
                //.When(i => i.TemplateID == ID.Parse("{BF513820-B38B-4B95-A7CF-61368F9266C3}") || i.TemplateID == ID.Parse("{433CAE91-7E7F-447C-A899-2CA3BC17B3BF}"))
                //.Then(i => CreateItem(i,
                //    name: i.TemplateID == ID.Parse("{BF513820-B38B-4B95-A7CF-61368F9266C3}") ? $"{((MultilistField)i.Fields["Fund Master"]).GetItems()[0]["Fund Name"]}" : $"UCITS {((MultilistField)i.Fields["Fund Master"]).GetItems()[0]["Fund Name"]}",
                //    templateId: "{9C693FF6-ED96-4B61-93F8-16930222DCF5}" // Product Folder Branch
                //))
                ////.Then(ResetVersions)
                //.Then(i => UpdateFields(i,
                //    fields: new FieldContainer().EnsureVersion("en", 1)))
                //.Then(i => UpdateFields(i,
                //    itemId: $"{i.ID}/Data/Bio Listing Team",
                //    fields: ((MultilistField)i.Fields["Fund Master"]).GetItems()[0].GetFields(
                //        fieldNames: new[] { "Investment Team" },
                //        renameFields: new() { ["Investment Team"] = "Bios" })
                // ))
                //// Mutual Fund share class pages
                //.When(i => i.TemplateID == ID.Parse("{1123E666-1383-4318-BE5F-9381979FADDD}") || i.TemplateID == ID.Parse("{E6D6E2A4-040E-4003-B206-1149A0A2C293}"))
                //.Then(i => CreateItem(i,
                //    name: $"{((MultilistField)i.Fields["Share Class Master"]).GetItems()[0]["Symbol"]}-{((MultilistField)((MultilistField)i.Fields["Share Class Master"]).GetItems()[0].Fields["Share Class Type"]).GetItems()[0]["Title"]}-Share",
                //    templateId: i.TemplateID.ToString() == "{1123E666-1383-4318-BE5F-9381979FADDD}" ? "{64A23BD2-C671-40D5-916C-F6CB3D193B5D}" : "{3B0D069B-D8D2-46D2-955A-6E2A71C24522}"  // Fund Page Branch
                //))
                ////.Then(ResetVersions)
                //.Then(i => UpdateFields(i,
                //    fields: i.GetFields(
                //        fieldNames: new[] {
                //            "Investor Types",
                //            "Locations",
                //            "Share Class Master",
                //            "Page Sub Title",
                //            "Summary",
                //            "Include in Sitemap XML",
                //            "Priority",
                //            "Exclude from Site Search",
                //            "Page Title",
                //            "Meta Description",
                //            "Meta Keywords",
                //            "OpenGraph Page Title",
                //            "OpenGraph Thumbnail Image",
                //            "OpenGraph Description",
                //        }.AddDefaultSystemFields(),
                //    renameFields: new() { ["Locations"] = "Countries" })
                //    .SetShared("Summary Prospectus Page", i.Parent?.Children["Summary Prospectus"]?.ID.ToString() ?? "[[Reset]]")
                //    .SetShared("__Renderings", PatchProductRenderings(i))
                //))
                //// Set fields on Mutual Fund Share Class item from page item
                //.Then(i => UpdateFields(i,
                //    itemId: ((MultilistField)i.Fields["Share Class Master"]).GetItems()[0].ID.ToString(),
                //    fields: i.GetFields(
                //        fieldNames: new[] {
                //        "MorningStar FactSheet Link",
                //        "Lipper Awards Page Content"
                //    })
                //))
                //// Data source items for US Mutual Fund share class pages
                //.When(i => i.TemplateID == ID.Parse("{1123E666-1383-4318-BE5F-9381979FADDD}"))
                //.Then(i => UpdateFields(i,
                //    itemId: $"{i.ID}/Data/Text Overview",
                //    fields: i.GetFields(
                //        fieldNames: new[] { "Fund Overview Body" },
                //        renameFields: new() { ["Fund Overview Body"] = "Text" })
                // ))
                //.Then(i => UpdateFields(i,
                //    itemId: $"{i.ID}/Data/PDP Hero",
                //    fields: () =>
                //    {
                //        var fields = new FieldContainer().EnsureVersion("en", 1);
                //        var quickLinks = i.Parent.GetFields(fieldNames: new[] { "Quick Links" }, includeStandardValues: true).Shared["Quick Links"];
                //        var quickLinksSplit = quickLinks.Split('|');
                //        fields.SetShared("Fact Sheet", $"<link text=\"Fact Sheet\" anchor=\"\" linktype=\"internal\" class=\"\" title=\"Fact Sheet\" target=\"_blank\" querystring=\"\" id=\"{quickLinksSplit[0]}\" />");
                //        fields.SetShared("Commentary", $"<link text=\"Commentary\" anchor=\"\" linktype=\"internal\" class=\"\" title=\"Commentary\" target=\"_blank\" querystring=\"\" id=\"{quickLinksSplit[1]}\" />");
                //        fields.SetShared("Prospectus", $"<link text=\"Prospectus\" anchor=\"\" linktype=\"internal\" class=\"\" title=\"Prospectus\" target=\"_blank\" querystring=\"\" id=\"{quickLinksSplit[2]}\" />");
                //        return fields;
                //    }
                // ))
                //// Data source items for Non-US Mutual Fund share class pages
                //.When(i => i.TemplateID == ID.Parse("{E6D6E2A4-040E-4003-B206-1149A0A2C293}"))
                //.Then(i => UpdateFields(i,
                //    itemId: $"{i.ID}/Data/Text Overview",
                //    fields: i.GetFields(
                //        fieldNames: new[] { "Fund Overview Body" },
                //        renameFields: new() { ["Fund Overview Body"] = "Text" })
                // ))
                //.Then(i => UpdateFields(i,
                //    itemId: $"{i.ID}/Data/PDP Hero",
                //    fields: () =>
                //    {
                //        var fields = new FieldContainer().EnsureVersion("en", 1);
                //        var quickLinks = i.Parent.GetFields(fieldNames: new[] { "Quick Links" }, includeStandardValues: true).Shared["Quick Links"];
                //        var quickLinksSplit = quickLinks.Split('|');
                //        fields.SetShared("Prospectus", $"<link text=\"Prospectus\" anchor=\"\" linktype=\"internal\" class=\"\" title=\"Prospectus\" target=\"_blank\" querystring=\"\" id=\"{quickLinksSplit[0]}\" />");
                //        fields.SetShared("PRIIPS", $"<link text=\"KIID\" anchor=\"\" linktype=\"internal\" class=\"\" title=\"KIID\" target=\"_blank\" querystring=\"\" id=\"{quickLinksSplit[1]}\" />");
                //        fields.SetShared("Fact Sheet", $"<link text=\"Fact Sheet\" anchor=\"\" linktype=\"internal\" class=\"\" title=\"Fact Sheet\" target=\"_blank\" querystring=\"\" id=\"{quickLinksSplit[2]}\" />");
                //        fields.SetShared("Commentary", $"<link text=\"Commentary\" anchor=\"\" linktype=\"internal\" class=\"\" title=\"Commentary\" target=\"_blank\" querystring=\"\" id=\"{quickLinksSplit[3]}\" />");

                //        return fields;
                //    }
                // ))

                //// Products - Pages - ETFs
                //.Path("/sitecore/content/TCW Dotcom/Products/ETFs")
                //.DescendantsOnly()
                //.When(i => i.TemplateID == ID.Parse("{8F20F9AB-C954-49DB-85E3-626046D339FD}"))
                //// Create Product Folder for each ETF
                //.Then(i => CreateItem(i,
                //    itemId: Helpers.GenerateId($"Product-Fund-Folder-{((MultilistField)i.Fields["ETF Master"]).GetItems()[0]["Symbol"]}").ToString("B").ToUpper(),
                //    name: $"{((MultilistField)i.Fields["ETF Master"]).GetItems()[0]["Fund Name"]}",
                //    parentId: "{82A1ECFA-0FAA-4F9C-8DD6-5AFB775875E5}",
                //    templateId: "{9C693FF6-ED96-4B61-93F8-16930222DCF5}" // Product Folder branch
                //))
                ////.Then(i => ResetVersions(i,
                ////    itemId: Helpers.GenerateId($"Product-Fund-Folder-{((MultilistField)i.Fields["ETF Master"]).GetItems()[0]["Symbol"]}").ToString("B").ToUpper()))
                //.Then(i => UpdateFields(i,
                //    itemId: Helpers.GenerateId($"Product-Fund-Folder-{((MultilistField)i.Fields["ETF Master"]).GetItems()[0]["Symbol"]}").ToString("B").ToUpper(),
                //    fields: new FieldContainer().EnsureVersion("en", 1)))
                //.Then(i => UpdateFields(i,
                //    itemId: $"{Helpers.GenerateId($"Product-Fund-Folder-{((MultilistField)i.Fields["ETF Master"]).GetItems()[0]["Symbol"]}").ToString("B").ToUpper()}/Data/Bio Listing Team",
                //    fields: ((MultilistField)i.Fields["ETF Master"]).GetItems()[0].GetFields(
                //        fieldNames: new[] { "Investment Team" },
                //        renameFields: new() { ["Investment Team"] = "Bios" })
                // ))
                //// Create ETF Page under Product Folder
                //.Then(i => CreateItem(i,
                //    name: $"{((MultilistField)i.Fields["ETF Master"]).GetItems()[0]["Symbol"]}",
                //    parentId: Helpers.GenerateId($"Product-Fund-Folder-{((MultilistField)i.Fields["ETF Master"]).GetItems()[0]["Symbol"]}").ToString("B").ToUpper(),
                //    templateId: "{E0EECF7D-DB66-4FB3-A421-96AF3E51F275}" // ETF Page branch
                //))
                //.Then(i => RenameItem(i, newName: $"{((MultilistField)i.Fields["ETF Master"]).GetItems()[0]["Symbol"]}"))
                ////.Then(ResetVersions)
                //.Then(i => UpdateFields(i,
                //    fields: i.GetFields(
                //        fieldNames: new[] {
                //            "Investor Types",
                //            "Locations",
                //            "Page Sub Title",
                //            "ETF Master",
                //            "Summary",
                //            "Include in Sitemap XML",
                //            "Priority",
                //            "Exclude from Site Search",
                //            "Page Title",
                //            "Meta Description",
                //            "Meta Keywords",
                //            "OpenGraph Page Title",
                //            "OpenGraph Thumbnail Image",
                //            "OpenGraph Description"
                //        }.AddDefaultSystemFields(),
                //    renameFields: new()
                //    {
                //        ["Locations"] = "Countries",
                //        ["ETF Master"] = "Share Class Master"
                //    })
                //    .SetShared("Summary Prospectus Page", i.Children["Summary Prospectus"]?.ID.ToString() ?? "[[Reset]]")
                //    .SetShared("__Renderings", PatchProductRenderings(i))
                //))
                //// Set fields on ETF Share Class item from page item
                //.Then(i => UpdateFields(i,
                //    itemId: ((MultilistField)i.Fields["ETF Master"]).GetItems()[0].ID.ToString(),
                //    fields: i.GetFields(
                //        fieldNames: new[] {
                //        "MorningStar FactSheet Link",
                //        "Lipper Awards Page Content"
                //    })
                //))
                //// Data source items for ETF share class pages
                //.Then(i => UpdateFields(i,
                //    itemId: $"{i.ID}/Data/Text Overview",
                //    fields: i.GetFields(
                //        fieldNames: new[] { "Fund Overview Body" },
                //        renameFields: new() { ["Fund Overview Body"] = "Text" })
                // ))

                //// Products - Pages - Summary Prospectus
                //.Path("/sitecore/content/TCW Dotcom/Products")
                //.DescendantsOnly()
                //.When(i => i.TemplateID == ID.Parse("{2AE91309-3495-46AE-A16A-BEF109E1F051}"))
                //.Then(i => CreateItem(i,
                //    parentId: i.Parent.TemplateName == "ETF Page" ? Helpers.GenerateId($"Product-Fund-Folder-{((MultilistField)i.Parent.Fields["ETF Master"]).GetItems()[0]["Symbol"]}").ToString("B").ToUpper() : i.ParentID.ToString(),
                //    templateId: "{10907006-E718-41BF-9AD8-44DC9E1BD64D}"))
                ////.Then(ResetVersions)
                //.Then(i => UpdateFields(i,
                //    fields: i.GetFields(fieldNames: new[] {
                //        "Locations",
                //        "Investor Types"
                //    }.AddDefaultSystemFields(),
                //    renameFields: new()
                //    {
                //        ["Locations"] = "Countries",
                //    })))
                //.Then(i => UpdateFields(i,
                //    itemId: $"{i.ID}/Data/Summary Prospectus",
                //    fields: i.GetFields(fieldNames: new[] {
                //        "Summary Prospectus Url",
                //        "Report Documents"
                //    })))

            #endregion

                .Execute();

            using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(stream, Encoding.UTF8);
            var options = new JsonSerializerOptions
            {
                //WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            foreach (var instruction in instructions)
                writer.WriteLine(JsonSerializer.Serialize(instruction, instruction.GetType(), options));
        }

        #region Actions
        //private static IEnumerable<IInstruction> HandleBio(Item item, string parent)
        //{
        //    yield return new ItemInstruction()
        //    {
        //        ItemId = item.ID.Guid,
        //        Name = item.Name,
        //        Parent = parent,
        //        TemplateId = item.TemplateID.Guid,
        //        Fields = GetFields(item).Prune()
        //    };
        //}

        //private static IEnumerable<IInstruction> UpsertItem(Item item, string parent = null, string templateId = null, bool updateName = false, bool updateParent = false, bool updateTemplate = false, bool updateFields = false, Dictionary<string, string> renameFields = null)
        //{
        //    yield return new ItemInstruction()
        //    {
        //        ItemId = item.ID.Guid,
        //        Name = item.Name,
        //        UpdateFields = updateFields,
        //        UpdateName = updateName,
        //        UpdateParent = updateParent,
        //        UpdateTemplate = updateTemplate,
        //        Parent = parent ?? item.ParentID.ToString(),
        //        TemplateId = templateId == null ? item.TemplateID.Guid : Guid.Parse(templateId),
        //        Fields = updateFields ? GetFields(item, renameFields: renameFields).Prune() : null
        //    };
        //}

        #if false
        private static string PatchProductRenderings(Item item)
        {
            var device = item.Database.Resources.Devices.GetAll().FirstOrDefault(d => d.Name == "Default");
            var renderings = item.Visualization.GetRenderings(device, false);
            if (!renderings.Any())
                return null;

            var dev = new DeviceDefinition {
                ID = "{FE5D7FDF-89C0-4D99-9AA3-B5FBD009C9F3}",
                Renderings = new ArrayList()
            };
            XNamespace Xdt = "http://schemas.microsoft.com/XML-Document-Transform";
            foreach (var rendering in renderings)
            {
                if (rendering.RenderingItem.Name != "Footnote List" && rendering.RenderingItem.Name != "Footnote")
                    continue;

                string renderingId = null;
                switch (rendering.RenderingItem.Name)
                {
                    case "Footnote List":
                        renderingId = "{6E9A661D-B997-42EC-A330-0E04F23561CE}";
                        break;
                    case "Footnote":
                        renderingId = "{568D5094-0A49-4167-866E-3008ACFF117E}";
                        break;
                }

                dev.Renderings.Add(new RenderingDefinition
                {
                    ItemID = renderingId,
                    Placeholder = "main",
                    Datasource = rendering.Settings.DataSource,
                    UniqueId = rendering.UniqueId,
                });
            }

            if (dev.Renderings.Count == 0)
                return null;

            var def = new LayoutDefinition() { Devices = new ArrayList { dev } };
            var doc = XDocument.Parse(def.ToXml());
            doc.Root.SetAttributeValue(XNamespace.Xmlns + "xdt", Xdt.NamespaceName);
            var xmlRoot = doc.Root!.Element("d");
            foreach (var r in xmlRoot.Elements("r"))
            {
                r.SetAttributeValue(Xdt + "Transform", "InsertIfMissing");
                r.SetAttributeValue(Xdt + "Locator", "Match(uid)");
            }

            return "[[XDT]]" + doc.ToString(SaveOptions.DisableFormatting);
        }

        private static IEnumerable<IInstruction> HandleInsight(Item item, DeviceItem device)
        {
            var fieldNames = new string[] {
                "Author", "Category", "Published Date", "PDF Link", "Article Thumbnail",
                "Exclude from Site Search", "Include In Sitemap XML", "Page Sub Title", "Priority", "Summary", "Page Type Name",
                "Investor Types", "Locations",
                "Body", "Summary",
                "Meta Description", "Meta Keywords", "OpenGraph Description", "OpenGraph Page Title", "OpenGraph Thumbnail Image", "Page Title"
            }.AddDefaultSystemFields();
            var renameFields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Body"] = "Legacy Body",
                ["Locations"] = "Countries"
            };
            var fields = item.GetFields(fieldNames: fieldNames, renameFields: renameFields);

            fields.ResetRenderings();

            //If item has a video datasource
            if (item.Name.Contains("VIDEO"))
            {
                var enItem = item.Versions.GetLatestVersion(Language.Parse("en"));
                var renderings = enItem.Visualization.GetRenderings(device, false);
                var videoSource = renderings.FirstOrDefault(r => r.RenderingID == ID.Parse("{4627FC38-9E76-457F-A541-787C744EA361}"))?.Settings?.DataSource;
                if (!string.IsNullOrEmpty(videoSource))
                    fields.SetShared("Legacy Video", videoSource);
                //var r = new RenderingDefinition
                //{
                //    ItemID = "{06877C0D-9927-4F85-8774-59BF669BD738}",
                //    Datasource = videoSource,
                //    Placeholder = "main",
                //    UniqueId = GenerateId("Video-{06877C0D-9927-4F85-8774-59BF669BD738}").ToString("B").ToUpperInvariant()
                //};
                //var def = new LayoutDefinition()
                //{
                //    Devices = new ArrayList() {
                //        new DeviceDefinition() {
                //            ID = device.ID.ToString(),
                //            Renderings = new ArrayList() { r }
                //        }
                //    }
                //};
                //var shared = (Dictionary<string, string>)fields["Shared"];
                //shared["__Renderings"] = def.ToXml();
            }

            yield return new UpdateFieldsInstruction()
            {
                ItemId = item.ID.ToString(),
                Fields = fields
            };
        }

        private static IEnumerable<IInstruction> HandleNewsMedia(Item item, DeviceItem device)
        {
            var includeFields = new string[] {
                "Author", "Category", "Published Date", "PDF Link", "Article Thumbnail",
                "Exclude from Site Search", "Include In Sitemap XML", "Page Sub Title", "Priority", "Summary", "Page Type Name",
                "Investor Types", "Locations",
                "Body", "Summary",
                "Meta Description", "Meta Keywords", "OpenGraph Description", "OpenGraph Page Title", "OpenGraph Thumbnail Image", "Page Title"
            }.AddDefaultSystemFields();
            var renameFields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Body"] = "Legacy Body",
                ["Locations"] = "Countries"
            };
            var fields = item.GetFields(includeFields, renameFields);

            fields.ResetRenderings();

            // News Media types will always have a video and footnotes
            var enItem = item.Versions.GetLatestVersion(Language.Parse("en"));
            var renderings = enItem.Visualization.GetRenderings(device, false);
            var videoSource = renderings.FirstOrDefault(r => r.RenderingID == ID.Parse("{4627FC38-9E76-457F-A541-787C744EA361}"))?.Settings?.DataSource;
            if (!string.IsNullOrEmpty(videoSource))
                fields.SetShared("Legacy Video", videoSource);

            var footnotesSource = renderings.FirstOrDefault(r => r.RenderingID == ID.Parse("{ADB909E3-01D5-4B35-B18F-24536BC09E43}"))?.Settings?.DataSource;
            if (!string.IsNullOrEmpty(footnotesSource))
                fields.SetShared("Legacy Footnotes", footnotesSource);

            yield return new UpdateFieldsInstruction()
            {
                ItemId = item.ID.ToString(),
                Fields = fields
            };
        }

        private static IEnumerable<IInstruction> HandleNewsPress(Item item)
        {
            var includeFields = new string[] {
                "Author", "Category", "Published Date", "PDF Link", "Article Thumbnail",
                "Exclude from Site Search", "Include In Sitemap XML", "Page Sub Title", "Priority", "Summary", "Page Type Name",
                "Investor Types", "Locations",
                "Body", "Summary",
                "Meta Description", "Meta Keywords", "OpenGraph Description", "OpenGraph Page Title", "OpenGraph Thumbnail Image", "Page Title"
            }.AddDefaultSystemFields();
            var renameFields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Body"] = "Legacy Body",
                ["Locations"] = "Countries"
            };
            var fields = item.GetFields(includeFields, renameFields);

            fields.ResetRenderings();

            yield return new UpdateFieldsInstruction()
            {
                ItemId = item.ID.ToString(),
                Fields = fields
            };
        }

        private static IEnumerable<IInstruction> HandleMyTcwLeftSections(Item item)
        {
            var fields = item.GetFields(fieldNames: new[] { "Left Sections" } );
            var leftSection = fields.Versioned["en"][1]["Left Sections"];
            if (string.IsNullOrEmpty(leftSection))
                yield break;

            var sectionItemIds = leftSection.Split('|');
            if (!leftSection.Any())
                yield break;

            foreach (var sectionId in sectionItemIds)
            {
                var sectionItem = item.Database.GetItem(ID.Parse(sectionId));
                switch (sectionItem.TemplateName)
                {
                    case "Content Section":
                        foreach (var articleRte in CreateItem(item, sectionItem.ID.ToString(), name: sectionItem.Name, parentId: item.ID+"/Data", "{B8E61A45-8F7A-43CC-8581-C7FA90852997}"))
                            yield return articleRte;
                        foreach (var articleRte in UpdateFields(sectionItem, fields: sectionItem.GetFields(fieldNames: new[] { "Body" }.AddDefaultSystemFields(), renameFields: new() { ["Body"] = "Content" })))
                            yield return articleRte;
                        break;
                    case "Media Section":
                        foreach (var documentList in CreateItem(item, sectionItem.ID.ToString(), name: sectionItem.Name, parentId: item.ID+"/Data", "{F6B16DC4-C47F-4362-A8C9-B074AD8EB12F}"))
                            yield return documentList;
                        foreach (var documentList in UpdateFields(sectionItem, fields: sectionItem.GetFields(fieldNames: new[] { "Media Items" }.AddDefaultSystemFields(), renameFields: new() { ["Media Items"] = "Documents" }).SetVersioned("Title", sectionItem.Name)))
                            yield return documentList;
                        break;
                }
            }
        }

        #endif
        private static IEnumerable<IInstruction> UpdateFields(SourceItem item, FieldContainer fields = null, string itemId = null)
        {
            yield return new UpdateFieldsInstruction()
            {
                ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                Fields = fields ?? item.GetFields()
            };
        }

        private static IEnumerable<IInstruction> UpdateFields(SourceItem item, Func<FieldContainer> fields, string itemId = null)
        {
            yield return new UpdateFieldsInstruction()
            {
                ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                Fields = fields?.Invoke() ?? item.GetFields()
            };
        }

        private static IEnumerable<IInstruction> CreateItem(SourceItem item, string itemId = null, string name = null, string parentId = null, string templateId = null)
        {
            Guid parsedTemplateId;
            yield return new CreateItemInstruction()
            {
                ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                Name = name ?? item.Name,
                Parent = parentId ?? item.ParentId.ToString("B").ToUpperInvariant(),
                TemplateId = Guid.TryParse(templateId, out parsedTemplateId) ? parsedTemplateId : item.TemplateId
            };
        }

        #endregion
    }

    public static class Helpers
    {
        public static readonly string[] SystemFields = new[]
        {
            "__Workflow", "__Workflow state",
            "__Sortorder", "__Display name",
            "__Created", "__Created by", "__Owner", "__Updated",
            "__Publish", "__Unpublish", "__Valid from", "__Valid to",
            "__Never publish", "__Masters", "__Standard values",
            "__Icon", "__Help"
        };
        private static readonly MD5 md5 = MD5.Create();

        public static string[] AddDefaultSystemFields(this IList<string> fieldNames)
        {
            if (fieldNames == null)
                return SystemFields;

            return fieldNames.Union(SystemFields).ToArray();
        }

        public static Guid GenerateId(string key)
        {
            return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(key)));
        }

        public static string RenameField(string fieldName, IDictionary<string, string> fieldMap)
        {
            return fieldMap?.TryGetValue(fieldName, out var newName) == true ? newName : fieldName;
        }

    }
}
