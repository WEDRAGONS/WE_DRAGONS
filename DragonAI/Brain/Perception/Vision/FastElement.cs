namespace DragonAI.Brain.Perception.Vision;
// Un elemento a schermo trovato dalla vista veloce (UIA / OCR / template).
public class FastElement
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";   // Button, Edit, Text, ListItem, ...
    public double X { get; set; }             // angolo alto-sinistra (coordinate schermo)
    public double Y { get; set; }
    public double W { get; set; }
    public double H { get; set; }
    public bool Enabled { get; set; } = true;
    public string Source { get; set; } = "uia"; // uia | ocr | template

    public int CenterX => (int)(X + W / 2);
    public int CenterY => (int)(Y + H / 2);

    public override string ToString() => $"{Type} \"{Name}\" @({CenterX},{CenterY}) [{Source}]";
}
