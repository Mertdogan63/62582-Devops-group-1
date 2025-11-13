using Xunit;


namespace unit.Player_test
{
    public class Player
    {
        [Theory]
        [InlineData("2000-1-03", 25)]
        [InlineData("2000-1-02", 25)]
        [InlineData("2000-1-04", 24)]
        public void getPlayerAge(string bDay, int realValue)
        {
            int age = 0;
            DateTime BirthDateDT = DateTime.Parse(bDay);
            DateTime testDate = DateTime.Parse("2025-01-03");

            age = testDate.Year - BirthDateDT.Year;
            if (testDate.DayOfYear < BirthDateDT.DayOfYear)
            {
                age--;
            }

            Assert.Equal(realValue, age);
        }

    }
}