using System;
using System.Collections.Generic;

namespace SkiCenterSystem.Models
{
    public class PriceList
    {
        public int PriceListId { get; set; }

        public string Name { get; set; } = "";

        public DateTime ValidFrom { get; set; }

        public DateTime ValidTo { get; set; }

        public bool IsActive { get; set; } = true;

        public string Description { get; set; } = "";

        // En prislista kan innehålla flera priser.
        public List<Price> Prices { get; set; } = new();
    }
}