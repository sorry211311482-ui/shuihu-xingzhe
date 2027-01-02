using NUnit.Framework;
using Xingzhe.Progression;

public class YangguTownTests
{
    [Test] public void CannotMeetBrotherBeforeTraining()
    {
        var j=new YangguJourney();
        Assert.False(j.AdvanceStreet(Street.Entry));
        Assert.False(j.AdvanceStreet(Street.Carry));
        Assert.AreEqual(Street.Entry,j.StreetStep);
    }

    [Test] public void ExistingTrainingSaveCanWalkHomeWithoutGrantingMoreXp()
    {
        var j=YangguJourney.Load("1|51");
        Assert.True(j.RoadClear);
        foreach(var stage in new[]{Street.Entry,Street.Crowd,Street.Brother,Street.Carry})
        {
            Assert.AreEqual(stage,j.StreetStep);
            Assert.True(j.AdvanceStreet(stage));
            Assert.False(j.AdvanceStreet(stage));
            j=YangguJourney.Load(j.Save());
            Assert.AreEqual(200,j.Xp);
        }
        Assert.AreEqual(Street.Door,j.StreetStep);
        Assert.False(j.AdvanceStreet(Street.Carry));
        Assert.True(j.ClaimStaff());
    }

    [Test] public void FamilyCheckpointKeepsGear()
    {
        var j=YangguJourney.Load("1|51");
        j.EquipBlade();
        j.WearBracers();
        j.AdvanceStreet(Street.Entry);
        j.AdvanceStreet(Street.Crowd);
        j.AdvanceStreet(Street.Brother);
        var saved=YangguJourney.Load(j.Save());
        Assert.AreEqual(Street.Carry,saved.StreetStep);
        Assert.True(saved.Blade && saved.Braced);
        Assert.False(saved.AdvanceStreet(Street.Entry));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void DinnerAndWarrantOnlyAdvanceOnce(bool delivery)
    {
        var j=YangguJourney.Load("1|51");
        Assert.False(j.Deliver());
        while(j.StreetStep!=Street.Carry) Assert.True(j.AdvanceStreet(j.StreetStep));
        if(delivery)
        {
            Assert.True(j.Offer());
            Assert.True(j.Deliver());
            j=YangguJourney.Load(j.Save());
            Assert.False(j.Deliver());
        }
        foreach(var stage in new[]{Street.Carry,Street.Door,Street.Kitchen,Street.Dinner,Street.Morning})
        {
            Assert.True(j.AdvanceStreet(stage));
            j=YangguJourney.Load(j.Save());
            Assert.False(j.AdvanceStreet(stage));
            Assert.AreEqual(delivery,j.Delivered);
        }
        Assert.AreEqual(Street.Warrant,j.StreetStep);
        Assert.False(j.AdvanceStreet(Street.Warrant));
        Assert.AreEqual(200,j.Xp);
    }
}

public class BasketRouteTests
{
    [TestCase(57f,BasketAction.None)]
    [TestCase(58f,BasketAction.Offer)]
    [TestCase(61f,BasketAction.Offer)]
    [TestCase(63f,BasketAction.None)]
    [TestCase(71f,BasketAction.Unload)]
    public void UnpromisedDeliveryStaysOptional(float z,BasketAction action)
    {
        var j=YangguJourney.Load("1|51");
        Assert.AreEqual(BasketAction.None,BasketRoute.At(j,z));
        while(j.StreetStep!=Street.Carry) Assert.True(j.AdvanceStreet(j.StreetStep));
        Assert.AreEqual(action,BasketRoute.At(j,z));
    }

    [Test] public void ResumeAtLastCompletedErrand()
    {
        var j=YangguJourney.Load("1|51");
        while(j.StreetStep!=Street.Carry) Assert.True(j.AdvanceStreet(j.StreetStep));
        Assert.AreEqual(57,BasketRoute.Resume(j));
        Assert.True(j.Offer());
        j=YangguJourney.Load(j.Save());
        Assert.AreEqual(60,BasketRoute.Resume(j));
        Assert.AreEqual(BasketAction.None,BasketRoute.At(j,60));
        Assert.AreEqual(BasketAction.Deliver,BasketRoute.At(j,64));
        Assert.True(j.Deliver());
        j=YangguJourney.Load(j.Save());
        Assert.AreEqual(64,BasketRoute.Resume(j));
        Assert.AreEqual(BasketAction.None,BasketRoute.At(j,64));
        Assert.AreEqual(BasketAction.Unload,BasketRoute.At(j,71));
    }
}
