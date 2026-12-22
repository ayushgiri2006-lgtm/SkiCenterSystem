using System;
using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class AccountingExport
    {
        public int AccountingExportId { get; set; }

        // Unikt nummer för exporten.
        public string ExportNumber { get; set; } = "";

        // Vilken period exporten gäller.
        public DateTime PeriodFrom { get; set; }

        public DateTime PeriodTo { get; set; }

        // Exempel: Skapad, Exporterad, Fel
        public string Status { get; set; } = "Skapad";

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? ExportedAt { get; set; }

        // Filnamn eller annan referens till exporten.
        public string FileReference { get; set; } = "";

        public string Comment { get; set; } = "";

        // En export kan innehålla flera bokföringsrader.
        public List<AccountingExportLine> Lines { get; set; } = new();
    }
}