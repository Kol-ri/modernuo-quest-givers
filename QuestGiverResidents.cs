using System;
using Server.Engines.MLQuests.Definitions;

namespace Server.QuestGivers;

/// <summary>
/// The people of Heartwood who are usually there already. All on Trammel, where ModernUO's own spawners once put them. No
/// tile is shared with another spawner.
/// </summary>
public static class QuestGiverResidents
{
    public static readonly Resident[] All =
    [
        new(typeof(Tyeelor), new Guid("c942e691-3f22-4183-9ad0-4e3c56b78ff6"), new Point3D(6989, 342, 0), 5),
        new(typeof(Athailon), new Guid("37a6b29b-551f-41f6-ae20-33dbff68cc00"), new Point3D(7011, 365, 0), 5),
        new(typeof(ElderTaellia), new Guid("0424b352-7f74-4edd-8980-50ce69793436"), new Point3D(7038, 387, 0), 4),
        new(typeof(ElderMallew), new Guid("26bbe0fb-1473-49e5-aa03-fc18016e5ab1"), new Point3D(7047, 390, 0), 4),
        new(typeof(ElderAbbein), new Guid("95be6eb5-fe8a-4286-a07a-acd4191e6fa8"), new Point3D(7043, 390, 0), 4),
        new(typeof(ElderVicaie), new Guid("422810dd-5bcf-4a71-aa7c-0cb36c4cf595"), new Point3D(7054, 390, 0), 4),
        new(typeof(ElderJothan), new Guid("d975254d-0a68-4d06-9f61-ff1309a47da0"), new Point3D(7056, 383, 0), 4),
        new(typeof(ElderAlethanian), new Guid("3ca73045-8522-4eda-864f-96e56cfb7bc8"), new Point3D(7056, 380, 0), 5),
        new(typeof(Rebinil), new Guid("0c18dbef-6795-4ef8-89a1-d2f521300306"), new Point3D(7089, 380, 0), 5),
        new(typeof(Aluniol), new Guid("c255962c-8a24-4855-81ee-27bef8b755c0"), new Point3D(7089, 383, 0), 5),
        new(typeof(Olaeni), new Guid("2a0de43a-e3ef-4be9-bbe7-bc3f7fe9601c"), new Point3D(7080, 363, 0), 4),
        new(typeof(Bolaevin), new Guid("37e2f981-48d0-4df4-aa22-757982fde030"), new Point3D(7066, 351, 0), 4),
        new(typeof(LorekeeperAneen), new Guid("859306b2-98ae-456e-a326-b4ea51f408f4"), new Point3D(7053, 337, 0), 4),
        new(typeof(Daelas), new Guid("e15ee584-739e-486d-bb9b-b90bce8708d9"), new Point3D(7036, 411, 7), 5),
        new(typeof(Alelle), new Guid("c9f5d2bf-081d-4425-a533-addafa11dcf7"), new Point3D(7028, 406, 7), 5)
    ];
}
