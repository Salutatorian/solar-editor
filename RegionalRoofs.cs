using static SolarEditor.RoofStyle;
using static SolarEditor.Finish;

namespace SolarEditor;

internal record RoofPreset(string Region, string Place, string Title, string Note, Roof Template);

internal static class RegionalRoofs
{
    // Illustrative dimensions. The catalogue describes geometry only. See ROOF-REFERENCES.md.
    static RoofPreset Example(string region, string place, string title, string note,
        RoofStyle style, Finish finish, float width, float depth, float height,
        float pitch, float heading, float layerMm) =>
        new(region, place, title, note, Roof.Create(0, style) with
        {
            Width = width, Depth = depth, Height = height, Pitch = pitch, Heading = heading,
            Finish = finish, Thickness = layerMm / 1000f
        });

    public static readonly RoofPreset[] All =
    [
        Example("Mariana Islands", "Saipan, CNMI", "Concrete house deck",
            "A low house with a clear cast-concrete slab. The membrane is omitted.",
            Flat, Concrete, 11, 8.4f, 3.1f, 0, 180, 125),
        Example("Mariana Islands", "Saipan, CNMI", "Corrugated house roof",
            "Two metal slopes meet along the long ridge of a single-storey home.",
            Gable, Corrugated, 10.4f, 7.2f, 3, 22, 160, .55f),
        Example("Mariana Islands", "Hagåtña, Guam", "Cast concrete hip",
            "Four sloping concrete faces simplify a roof with a moulded tile pattern.",
            Hip, Concrete, 13, 9, 3.4f, 19, 205, 140),

        Example("Asia", "Okinawa, Japan", "Red-tile house",
            "A broad tiled hip with a short ridge and two triangular end faces.",
            Hip, Tile, 11.8f, 9.2f, 2.9f, 24, 170, 18),
        Example("Asia", "New Territories, Hong Kong", "Courtyard hall",
            "One tiled hall from a courtyard layout. Add another across the court.",
            Gable, Tile, 12.6f, 6.4f, 4.2f, 25, 180, 15),
        Example("Asia", "Kerala, India", "Steep tiled wing",
            "A sloping clay-tile roof over one rectangular wing of a larger home.",
            Hip, Tile, 14, 7.6f, 3.1f, 36, 135, 16),
        Example("Asia", "Southern India", "Concrete terrace",
            "A rectangular slab over a two-storey house. The stair enclosure is omitted.",
            Flat, Concrete, 8.4f, 11.6f, 6.2f, 0, 110, 150),
        Example("Asia", "Philippines", "Compact metal gable",
            "A narrow corrugated roof with room for short rows on either slope.",
            Gable, Corrugated, 7.2f, 5.4f, 2.7f, 28, 195, .45f),
        Example("Asia", "Madura, Indonesia", "Tiled pyramid",
            "A square interpretation of a limasan roof, with four faces meeting at a point.",
            Pyramid, Tile, 8.6f, 8.6f, 3, 32, 20, 17),

        Example("Africa", "Cape Town, South Africa", "District Six row house",
            "A narrow stretch of corrugated roofing between two party walls.",
            Gable, Corrugated, 6.2f, 8, 5.6f, 26, 350, .5f),
        Example("Africa", "Johannesburg, South Africa", "Stoep house",
            "A corrugated hip over the main house. The side gable is omitted.",
            Hip, Corrugated, 13.8f, 10.2f, 3.3f, 29, 5, .58f),
        Example("Africa", "Kenya", "Mabati single slope",
            "One uninterrupted plane of ribbed metal descends towards the front edge.",
            Shed, Tin, 11.2f, 6.8f, 3, 12, 10, .5f),
        Example("Africa", "Ghana", "Compound house wing",
            "A metal hip covers one wing. Add more wings around an open courtyard.",
            Hip, Corrugated, 15.4f, 6.6f, 3.2f, 24, 185, .48f),
        Example("Africa", "Cairo, Egypt", "Apartment roof slab",
            "A broad, level concrete deck above a mid-rise block.",
            Flat, Concrete, 19.5f, 12.8f, 16, 0, 175, 160),

        Example("Russia", "Moscow region", "Low seam roof",
            "A wide house with shallow standing-seam slopes and a long ridge.",
            Gable, StandingSeam, 20.8f, 11.6f, 3.5f, 15, 180, .55f),
        Example("Russia", "St Petersburg", "Folded metal hip",
            "A long pitched city roof with folded metal seams and clipped ends.",
            Hip, StandingSeam, 26, 12.4f, 15.6f, 26, 145, .7f),
        Example("Russia", "Siberia", "Precast housing block",
            "A flat roof over an elongated housing block. Slab joints are omitted.",
            Flat, Concrete, 31, 11.8f, 12.5f, 0, 185, 180),

        Example("Europe", "Kent, England", "Steep clay-tile roof",
            "Two steep faces simplify a traditional tiled cottage roof.",
            Gable, Tile, 9.6f, 6.8f, 4.5f, 44, 210, 13),
        Example("Europe", "Fiesole, Italy", "Tuscan villa",
            "A low terracotta hip with an open ridge line and no chimneys.",
            Hip, Tile, 18.6f, 12.2f, 8.2f, 21, 165, 18),
        Example("Europe", "Flakstad, Norway", "Zinc summer house",
            "A simple gable carries standing-seam zinc down both slopes.",
            Gable, StandingSeam, 12.2f, 6.8f, 3.2f, 39, 195, .8f),

        Example("North America", "Cape Cod, USA", "Shingled cottage",
            "A steep ridge roof with two clean shingled faces and no dormers.",
            Gable, Shingle, 10.2f, 7.4f, 3.4f, 42, 160, 9),
        Example("North America", "Palm Springs, USA", "Butterfly house",
            "Two planes fall towards a central valley. Timber represents the deck.",
            Butterfly, Timber, 16.8f, 10.6f, 3.2f, 10, 180, 22),
        Example("North America", "Miami Beach, USA", "Barrel-tile villa",
            "A shallow hip with a clay-tile surface and triangular ends.",
            Hip, Tile, 15.2f, 10.8f, 6.5f, 23, 195, 20),
        Example("North America", "Montebello, Québec, Canada", "Metal storehouse",
            "A narrow metal gable simplifies the flared eaves of a historic storehouse.",
            Gable, StandingSeam, 12.8f, 7, 4.4f, 40, 155, .65f),
        Example("North America", "Oaxaca, Mexico", "Coastal roof terrace",
            "The level terrace is modelled separately from the adjoining pitched roof.",
            Flat, Concrete, 11.4f, 6.5f, 3.6f, 0, 205, 145),

        Example("Central America", "Limón, Costa Rica", "Caribbean zinc roof",
            "A steep sheet-metal gable over a compact house near the coast.",
            Gable, Corrugated, 9.8f, 6.6f, 3.5f, 38, 170, .5f),
        Example("Central America", "Antigua Guatemala", "Tiled courtyard wing",
            "One long clay-tiled wing leaves space beside it for a courtyard.",
            Gable, Tile, 15.6f, 5.8f, 3.8f, 30, 185, 18),

        Example("South America", "Minas Gerais, Brazil", "Farmhouse hip",
            "Four tiled slopes cover a long rectangular farmhouse.",
            Hip, Tile, 16.4f, 9.4f, 3.4f, 24, 355, 17),
        Example("South America", "Castro, Chiloé, Chile", "Waterside metal roof",
            "A narrow gable uses corrugated metal inspired by the waterfront buildings.",
            Gable, Corrugated, 11.4f, 6.2f, 5.4f, 35, 15, .55f),
        Example("South America", "Peru", "Urban slab roof",
            "A flat concrete layer represents a ribbed slab with hollow infill.",
            Flat, Concrete, 7.8f, 13.2f, 9.3f, 0, 15, 200),

        Example("Australia & Oceania", "Brisbane, Australia", "Queenslander pyramid",
            "Four steep corrugated faces meet at the apex above a square core.",
            Pyramid, Corrugated, 9.2f, 9.2f, 3.6f, 34, 0, .48f),
        Example("Australia & Oceania", "Brisbane, Australia", "Verandah house",
            "The main hipped roof is separate from the lower verandah slope.",
            Hip, Corrugated, 12, 9, 4.1f, 27, 10, .53f),
        Example("Australia & Oceania", "Auckland, New Zealand", "Hobsonville single slope",
            "One raked steel roof over a compact urban home.",
            Shed, Tin, 10.4f, 6.2f, 3, 11, 350, .55f),
        Example("Australia & Oceania", "Fiji", "Island hip",
            "Four corrugated faces meet along a short ridge.",
            Hip, Corrugated, 10, 7.6f, 3.1f, 30, 5, .55f),
        Example("Australia & Oceania", "Lae, Papua New Guinea", "Classroom block",
            "A long corrugated school roof gives two wide faces for panel rows.",
            Gable, Corrugated, 21.6f, 8.4f, 3.6f, 22, 15, .6f)
    ];
}
