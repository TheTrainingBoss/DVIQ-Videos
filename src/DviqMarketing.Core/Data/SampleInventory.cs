namespace DviqMarketing.Core.Data;

/// <summary>Fifteen fictional cars for the sample dealership inventory.</summary>
public static class SampleInventory
{
    public static IReadOnlyList<Vehicle> Vehicles { get; } = Build();

    private static List<Vehicle> Build()
    {
        var cars = new List<(string Wmi, Vehicle Car)>
        {
            ("JTM", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2025, Make = "Toyota", Model = "RAV4 Hybrid", Trim = "XLE Premium",
                BodyStyle = "SUV", ExteriorColor = "Blueprint Blue", InteriorColor = "Black SofTex", Mileage = 8412, Price = 34995m,
                Drivetrain = "AWD", Engine = "2.5L 4-cyl Hybrid", Transmission = "eCVT", FuelType = "Hybrid", Condition = "Used",
                Features = ["Power moonroof", "Blind spot monitor", "Wireless Apple CarPlay", "Heated front seats", "Toyota Safety Sense 3.0"] }),
            ("1HG", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2024, Make = "Honda", Model = "Accord", Trim = "Sport 2.0T",
                BodyStyle = "Sedan", ExteriorColor = "Platinum White Pearl", InteriorColor = "Black Leather", Mileage = 18230, Price = 28750m,
                Drivetrain = "FWD", Engine = "1.5L Turbo 4-cyl", Transmission = "CVT", FuelType = "Gasoline", Condition = "CPO",
                Features = ["19-inch black alloy wheels", "12.3-inch touchscreen", "Adaptive cruise control", "Bose premium audio", "Lane keeping assist"] }),
            ("1FT", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2023, Make = "Ford", Model = "F-150", Trim = "Lariat SuperCrew",
                BodyStyle = "Pickup", ExteriorColor = "Antimatter Blue", InteriorColor = "Black Leather", Mileage = 27640, Price = 47900m,
                Drivetrain = "4WD", Engine = "3.5L EcoBoost V6", Transmission = "10-speed automatic", FuelType = "Gasoline", Condition = "Used",
                Features = ["Pro Power Onboard 2kW", "Twin-panel moonroof", "B&O sound system", "Max trailer tow package", "360-degree camera"] }),
            ("7SA", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2024, Make = "Tesla", Model = "Model Y", Trim = "Long Range",
                BodyStyle = "SUV", ExteriorColor = "Pearl White", InteriorColor = "White Vegan Leather", Mileage = 11980, Price = 38400m,
                Drivetrain = "AWD", Engine = "Dual Motor Electric", Transmission = "Single-speed", FuelType = "Electric", Condition = "Used",
                Features = ["310-mile EPA range", "Glass roof", "Autopilot", "15-inch touchscreen", "Heated rear seats"] }),
            ("5UX", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2022, Make = "BMW", Model = "X5", Trim = "xDrive40i",
                BodyStyle = "SUV", ExteriorColor = "Carbon Black Metallic", InteriorColor = "Cognac Vernasca Leather", Mileage = 31205, Price = 49800m,
                Drivetrain = "AWD", Engine = "3.0L Turbo Inline-6", Transmission = "8-speed automatic", FuelType = "Gasoline", Condition = "CPO",
                Features = ["Panoramic moonroof", "Harman Kardon audio", "Head-up display", "Parking assistant", "Heated steering wheel"] }),
            ("1GC", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2025, Make = "Chevrolet", Model = "Silverado 1500", Trim = "LT Trail Boss",
                BodyStyle = "Pickup", ExteriorColor = "Summit White", InteriorColor = "Jet Black Cloth", Mileage = 4120, Price = 52450m,
                Drivetrain = "4WD", Engine = "5.3L V8", Transmission = "10-speed automatic", FuelType = "Gasoline", Condition = "Used",
                Features = ["2-inch factory lift", "Z71 off-road package", "Multi-Flex tailgate", "13.4-inch touchscreen", "Trailering package"] }),
            ("4S4", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2024, Make = "Subaru", Model = "Outback", Trim = "Onyx Edition XT",
                BodyStyle = "Wagon", ExteriorColor = "Autumn Green Metallic", InteriorColor = "Gray StarTex", Mileage = 15760, Price = 36200m,
                Drivetrain = "AWD", Engine = "2.4L Turbo Boxer 4-cyl", Transmission = "CVT", FuelType = "Gasoline", Condition = "Used",
                Features = ["X-MODE dual-function", "Water-repellent StarTex upholstery", "11.6-inch touchscreen", "EyeSight driver assist", "Power rear gate"] }),
            ("1C4", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2023, Make = "Jeep", Model = "Wrangler", Trim = "Rubicon 4-Door",
                BodyStyle = "SUV", ExteriorColor = "Firecracker Red", InteriorColor = "Black Cloth", Mileage = 22310, Price = 44995m,
                Drivetrain = "4WD", Engine = "3.6L V6", Transmission = "8-speed automatic", FuelType = "Gasoline", Condition = "Used",
                Features = ["Rock-Trac 4x4 system", "Electronic sway bar disconnect", "Removable hardtop", "33-inch all-terrain tires", "Front and rear lockers"] }),
            ("KM8", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2025, Make = "Hyundai", Model = "Tucson", Trim = "Limited",
                BodyStyle = "SUV", ExteriorColor = "Amazon Gray", InteriorColor = "Black Leather", Mileage = 6890, Price = 33250m,
                Drivetrain = "AWD", Engine = "2.5L 4-cyl", Transmission = "8-speed automatic", FuelType = "Gasoline", Condition = "Used",
                Features = ["Panoramic sunroof", "Ventilated front seats", "Dual 12.3-inch displays", "Highway Driving Assist", "Bose premium audio"] }),
            ("JM3", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2024, Make = "Mazda", Model = "CX-5", Trim = "2.5 Turbo Signature",
                BodyStyle = "SUV", ExteriorColor = "Soul Red Crystal", InteriorColor = "Caturra Brown Nappa Leather", Mileage = 12450, Price = 35600m,
                Drivetrain = "AWD", Engine = "2.5L Turbo 4-cyl", Transmission = "6-speed automatic", FuelType = "Gasoline", Condition = "Used",
                Features = ["256 hp turbo engine", "Nappa leather seats", "Bose 10-speaker audio", "360-degree view monitor", "Head-up display"] }),
            ("5XY", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2026, Make = "Kia", Model = "Telluride", Trim = "SX X-Pro",
                BodyStyle = "SUV", ExteriorColor = "Everlasting Silver", InteriorColor = "Navy Leather", Mileage = 12, Price = 54990m,
                Drivetrain = "AWD", Engine = "3.8L V6", Transmission = "8-speed automatic", FuelType = "Gasoline", Condition = "New",
                Features = ["Seating for 7", "All-terrain tires", "Dual sunroofs", "Harman Kardon audio", "Highway Driving Assist 2"] }),
            ("2T2", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2023, Make = "Lexus", Model = "RX 350", Trim = "F Sport Handling",
                BodyStyle = "SUV", ExteriorColor = "Eminent White Pearl", InteriorColor = "Circuit Red Leather", Mileage = 24870, Price = 51900m,
                Drivetrain = "AWD", Engine = "2.4L Turbo 4-cyl", Transmission = "8-speed automatic", FuelType = "Gasoline", Condition = "CPO",
                Features = ["Adaptive variable suspension", "Mark Levinson audio", "14-inch touchscreen", "Panoramic glass roof", "Lexus Safety System+ 3.0"] }),
            ("1FA", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2022, Make = "Ford", Model = "Mustang", Trim = "GT Premium Fastback",
                BodyStyle = "Coupe", ExteriorColor = "Grabber Blue", InteriorColor = "Ebony Leather", Mileage = 19340, Price = 39500m,
                Drivetrain = "RWD", Engine = "5.0L Coyote V8", Transmission = "6-speed manual", FuelType = "Gasoline", Condition = "Used",
                Features = ["460 hp V8", "Active valve performance exhaust", "Recaro seats", "B&O sound system", "Brembo brakes"] }),
            ("W1K", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2024, Make = "Mercedes-Benz", Model = "C 300", Trim = "4MATIC Sedan",
                BodyStyle = "Sedan", ExteriorColor = "Selenite Grey Metallic", InteriorColor = "Black MB-Tex", Mileage = 14620, Price = 45800m,
                Drivetrain = "AWD", Engine = "2.0L Turbo 4-cyl Mild Hybrid", Transmission = "9-speed automatic", FuelType = "Gasoline", Condition = "CPO",
                Features = ["11.9-inch MBUX touchscreen", "Burmester 3D sound", "64-color ambient lighting", "Panorama roof", "Driver Assistance Package"] }),
            ("1C6", new Vehicle {
                StockNumber = "", Vin = "", ModelYear = 2023, Make = "Ram", Model = "1500", Trim = "Big Horn Crew Cab",
                BodyStyle = "Pickup", ExteriorColor = "Delmonico Red Pearl", InteriorColor = "Diesel Gray Cloth", Mileage = 29880, Price = 41750m,
                Drivetrain = "4WD", Engine = "5.7L HEMI V8 eTorque", Transmission = "8-speed automatic", FuelType = "Gasoline", Condition = "Used",
                Features = ["12-inch Uconnect touchscreen", "RamBox cargo management", "Level 2 equipment group", "Trailer tow package", "Remote start"] }),
        };

        var vehicles = new List<Vehicle>(cars.Count);
        for (int i = 0; i < cars.Count; i++)
        {
            (string wmi, Vehicle car) = cars[i];
            vehicles.Add(car with
            {
                StockNumber = $"DV-{1001 + i}",
                Vin = VinGenerator.Create(wmi, car.ModelYear, seed: 20260 + i * 7919),
            });
        }
        return vehicles;
    }
}
