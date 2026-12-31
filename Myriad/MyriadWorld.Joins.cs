namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private static void SetPairWall(MyriadHouse a,MyriadHouse b,int side,bool open)
        {
            a.Join(side,open);
            b.Join(side<=2?side<<2:side>>2,open);
        }

        private void SetJoined(int i,bool open)
        {
            var a=ById[(int)MyriadDeck.Gallery,2*i];
            var b=ById[(int)MyriadDeck.Gallery,2*i+1];
            SetPairWall(a,b,openSides[i],open);
        }

        private void FoldJoins()
        {
            for(int i=0;i<8;i++)
                if(openSides[i]!=0 && (affects[2*i] || affects[2*i+1]))SetJoined(i,false);
        }

        private void ReopenJoins()
        {
            for(int i=0;i<8;i++)if(openSides[i]!=0)SetJoined(i,true);
        }

        private void TickJoins()
        {
            for(int i=0;i<16;i++)ById[(int)MyriadDeck.Gallery,i].LiftWall();
        }
    }
}
